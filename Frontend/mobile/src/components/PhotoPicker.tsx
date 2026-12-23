import * as ImagePicker from 'expo-image-picker'
import { Camera, ImagePlus, X } from 'lucide-react-native'
import { useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Image, Linking, Platform, Pressable, StyleSheet, View } from 'react-native'
import { bookingsApi } from '../api/bookings'
import { localDigits } from '../i18n'
import { errorText } from '../lib/errorText'
import type { PickedPhoto } from '../lib/photos'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'
import { Banner } from './Banner'
import { Button } from './Button'
import { ProgressBar } from './ProgressBar'

const maxBytes = 8 * 1024 * 1024 // Server limit for images (FilesOptions.MaxImageBytes).
let counter = 0

/**
 * Up to `max` photos from the camera or the photo library, each uploaded straight away. The camera permission is
 * asked only after the person chooses "Take a photo", with the reason shown first (D-086); the photo library uses
 * the system picker, which needs no permission on current Android and iOS.
 */
export function PhotoPicker({ photos, onChange, purpose, max = 5, label }: {
  photos: PickedPhoto[]
  onChange: (photos: PickedPhoto[]) => void
  purpose: 'BookingPhoto' | 'CaseEvidence' | 'WorkEvidence' | 'ChatPhoto'
  max?: number
  label: string
}) {
  const { t, i18n } = useTranslation()
  const [choosing, setChoosing] = useState(false)
  const [problem, setProblem] = useState<string | null>(null)
  const [cameraRefused, setCameraRefused] = useState(false)
  const lang = i18n.language

  // Results arrive one by one; work on the latest list so parallel uploads don't overwrite each other.
  const latest = useRef(photos)
  useEffect(() => { latest.current = photos }, [photos])
  function publish(next: PickedPhoto[]) {
    latest.current = next
    onChange(next)
  }
  function patch(key: string, change: Partial<PickedPhoto>) {
    publish(latest.current.map((p) => (p.key === key ? { ...p, ...change } : p)))
  }

  async function upload(photo: PickedPhoto) {
    patch(photo.key, { status: 'uploading', error: undefined, progress: 0 })
    try {
      const result = await bookingsApi.upload({ uri: photo.uri, name: photo.name, type: photo.type }, purpose,
        (progress) => patch(photo.key, { progress }))
      patch(photo.key, { status: 'done', uploadId: result.uploadId, progress: 1 })
    } catch (error) {
      patch(photo.key, { status: 'failed', error: errorText(t, error) })
    }
  }

  async function pick(source: 'camera' | 'library') {
    setProblem(null)
    setCameraRefused(false)
    if (source === 'camera') {
      const permission = await ImagePicker.requestCameraPermissionsAsync()
      if (!permission.granted) {
        setCameraRefused(true)
        return
      }
    }
    const room = max - photos.length
    const options: ImagePicker.ImagePickerOptions = { mediaTypes: ['images'], quality: 0.7, exif: false }
    const result = source === 'camera'
      ? await ImagePicker.launchCameraAsync(options)
      : await ImagePicker.launchImageLibraryAsync({ ...options, allowsMultipleSelection: room > 1, selectionLimit: room })
    if (result.canceled) return
    setChoosing(false)
    if (result.assets.length > room) setProblem(t('photos.tooMany', { max: localDigits(max, lang) }))
    const added: PickedPhoto[] = []
    for (const asset of result.assets.slice(0, Math.max(room, 0))) {
      if (asset.fileSize && asset.fileSize > maxBytes) {
        setProblem(t('photos.tooBig', { mb: localDigits(8, lang) }))
        continue
      }
      const type = asset.mimeType ?? 'image/jpeg'
      if (!/^image\/(jpeg|png|webp)$/.test(type)) {
        setProblem(t('photos.wrongType'))
        continue
      }
      counter += 1
      added.push({ key: `photo-${Date.now()}-${counter}`, name: asset.fileName ?? `photo-${counter}.jpg`, uri: asset.uri, type, status: 'uploading' })
    }
    publish([...latest.current, ...added])
    for (const photo of added) void upload(photo)
  }

  return (
    <View style={styles.wrap}>
      <AppText variant="bodyStrong">{label}</AppText>
      <AppText variant="small" tone="muted">{max === 1
        ? t('photos.helperOne', { mb: localDigits(8, lang) })
        : t('photos.helper', { max: localDigits(max, lang), mb: localDigits(8, lang) })}</AppText>
      {problem && <Banner tone="danger">{problem}</Banner>}
      {photos.length > 0 && (
        <View style={styles.grid}>
          {photos.map((p) => (
            <View key={p.key} style={styles.item}>
              <Image source={{ uri: p.uri }} style={styles.thumb} accessibilityIgnoresInvertColors />
              <AppText variant="caption" tone={p.status === 'failed' ? 'danger' : 'muted'} numberOfLines={2}>
                {p.status === 'uploading' ? t('photos.uploading') : p.status === 'failed' ? t('photos.failed') : t('photos.uploaded')}
              </AppText>
              {p.status === 'uploading'
                ? <ProgressBar value={p.progress} label={t('photos.uploading')} testID={`progress-${p.key}`} />
                : null}
              {p.status === 'failed' && <Button variant="link" label={t('common.retry')} onPress={() => void upload(p)} />}
              <Pressable accessibilityRole="button" accessibilityLabel={t('photos.removeNamed', { name: p.name })}
                onPress={() => publish(latest.current.filter((x) => x.key !== p.key))}
                style={styles.remove} hitSlop={8}>
                <X color={color.onPrimary} size={16} />
              </Pressable>
            </View>
          ))}
        </View>
      )}
      {photos.length < max && (choosing ? (
        <View style={styles.choose}>
          <AppText variant="small">{t('mobile.photosWhy')}</AppText>
          {Platform.OS !== 'web' && (
            <Pressable accessibilityRole="button" onPress={() => void pick('camera')} style={styles.source} testID="photo-camera">
              <Camera color={color.primary} size={22} />
              <AppText variant="bodyStrong" tone="primary">{t('mobile.takePhoto')}</AppText>
            </Pressable>
          )}
          <Pressable accessibilityRole="button" onPress={() => void pick('library')} style={styles.source} testID="photo-library">
            <ImagePlus color={color.primary} size={22} />
            <AppText variant="bodyStrong" tone="primary">{t('mobile.choosePhotos')}</AppText>
          </Pressable>
          {cameraRefused && (
            <>
              <Banner tone="warning">{t('mobile.cameraRefused')}</Banner>
              <Button variant="link" label={t('mobile.openSettings')} onPress={() => void Linking.openSettings()} />
            </>
          )}
          <Button variant="link" label={t('common.cancel')} onPress={() => { setChoosing(false); setCameraRefused(false) }} />
        </View>
      ) : (
        <Button variant="secondary" label={t('photos.add')} onPress={() => setChoosing(true)} testID="add-photos" />
      ))}
    </View>
  )
}

const styles = StyleSheet.create({
  wrap: { gap: space[2] },
  grid: { flexDirection: 'row', flexWrap: 'wrap', gap: space[3] },
  item: { width: 96, gap: 2 },
  thumb: { width: 96, height: 96, borderRadius: radius.sm, backgroundColor: color.border },
  remove: { position: 'absolute', top: 4, right: 4, width: 26, height: 26, borderRadius: 13,
    backgroundColor: 'rgba(15, 23, 42, 0.7)', alignItems: 'center', justifyContent: 'center' },
  choose: { gap: space[2], padding: space[3], borderRadius: radius.md, borderWidth: 1, borderColor: color.border, backgroundColor: color.surface },
  source: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget, paddingHorizontal: space[2] },
})
