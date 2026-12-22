import * as ImagePicker from 'expo-image-picker'
import { Camera, Check, ImagePlus, Plus } from 'lucide-react-native'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Image, Linking, Platform, Pressable, StyleSheet, View } from 'react-native'
import { bookingsApi } from '../api/bookings'
import { localDigits } from '../i18n'
import { errorText } from '../lib/errorText'
import { color, radius, space, touchTarget } from '../theme'
import { AppText } from './AppText'
import { ProgressBar } from './ProgressBar'
import { Banner } from './Banner'
import { Button } from './Button'

export interface SlotValue {
  /** New upload to send with the form. */
  uploadId?: string
  /** A file already on record (kept when nothing new is chosen). */
  existing?: boolean
  previewUri?: string
}

const maxBytes = 8 * 1024 * 1024
let counter = 0

/**
 * One photo for a form (ID front, selfie, certificate, profile photo): taken with the camera or chosen from the
 * gallery, uploaded straight away and private on the server. The camera permission is asked only after "Take a
 * photo", with the reason shown first (D-086). `camera` picks the front camera for a selfie.
 */
export function PhotoSlot({ label, helper, value, onChange, purpose, camera = 'back', error, disabled, testID }: {
  label: string
  helper?: string
  value: SlotValue
  onChange: (value: SlotValue) => void
  purpose: 'KycDocument' | 'ProfilePhoto'
  camera?: 'front' | 'back'
  error?: string
  disabled?: boolean
  testID?: string
}) {
  const { t, i18n } = useTranslation()
  const [choosing, setChoosing] = useState(false)
  const [uploading, setUploading] = useState(false)
  const [progress, setProgress] = useState<number | undefined>(undefined)
  const [problem, setProblem] = useState<string | null>(null)
  const [cameraRefused, setCameraRefused] = useState(false)
  const has = !!value.uploadId || !!value.existing

  async function pick(source: 'camera' | 'library') {
    setProblem(null)
    setCameraRefused(false)
    if (source === 'camera') {
      const permission = await ImagePicker.requestCameraPermissionsAsync()
      if (!permission.granted) { setCameraRefused(true); return }
    }
    const options: ImagePicker.ImagePickerOptions = { mediaTypes: ['images'], quality: 0.7, exif: false }
    const result = source === 'camera'
      ? await ImagePicker.launchCameraAsync({ ...options, cameraType: camera === 'front' ? ImagePicker.CameraType.front : ImagePicker.CameraType.back })
      : await ImagePicker.launchImageLibraryAsync(options)
    if (result.canceled || !result.assets[0]) return
    const asset = result.assets[0]
    setChoosing(false)
    const type = asset.mimeType ?? 'image/jpeg'
    if (asset.fileSize && asset.fileSize > maxBytes) { setProblem(t('photos.tooBig', { mb: localDigits(8, i18n.language) })); return }
    if (!/^image\/(jpeg|png|webp)$/.test(type)) { setProblem(t('photos.wrongType')); return }
    counter += 1
    setUploading(true)
    setProgress(0)
    try {
      const uploaded = await bookingsApi.upload({ uri: asset.uri, name: asset.fileName ?? `photo-${counter}.jpg`, type }, purpose, setProgress)
      onChange({ uploadId: uploaded.uploadId, previewUri: asset.uri })
    } catch (failure) {
      setProblem(errorText(t, failure))
    } finally {
      setUploading(false)
    }
  }

  return (
    <View style={styles.wrap} testID={testID}>
      <AppText variant="bodyStrong">{label}</AppText>
      {helper && <AppText variant="small" tone="muted">{helper}</AppText>}
      <View style={[styles.row, error ? styles.rowError : null]}>
        {value.previewUri
          ? <Image source={{ uri: value.previewUri }} style={styles.thumb} accessibilityIgnoresInvertColors />
          : (
            <View style={[styles.thumb, styles.empty, has && styles.done]}>
              {has ? <Check color={color.success} size={26} /> : <Plus color={color.textMuted} size={26} />}
            </View>
          )}
        <View style={{ flex: 1, gap: space[1] }}>
          <AppText variant="small" tone={has ? 'success' : 'muted'}>
            {uploading ? t('photos.uploading') : value.uploadId ? t('mobile.photoUploaded') : value.existing ? t('apply.file.onFile') : t('apply.file.none')}
          </AppText>
          {uploading ? <ProgressBar value={progress} label={t('photos.uploading')} testID={testID ? `${testID}-progress` : undefined} /> : !disabled && !choosing && (
            <Button variant="link" label={has ? t('apply.file.replace') : t('apply.file.choose')} onPress={() => setChoosing(true)}
              testID={testID ? `${testID}-choose` : undefined} />
          )}
        </View>
      </View>
      {choosing && (
        <View style={styles.choose}>
          <AppText variant="small">{t('mobile.slotWhy')}</AppText>
          {Platform.OS !== 'web' && (
            <Pressable accessibilityRole="button" onPress={() => void pick('camera')} style={styles.source}>
              <Camera color={color.primary} size={22} />
              <AppText variant="bodyStrong" tone="primary">{t('mobile.takePhoto')}</AppText>
            </Pressable>
          )}
          <Pressable accessibilityRole="button" onPress={() => void pick('library')} style={styles.source}
            testID={testID ? `${testID}-library` : undefined}>
            <ImagePlus color={color.primary} size={22} />
            <AppText variant="bodyStrong" tone="primary">{t('mobile.choosePhoto')}</AppText>
          </Pressable>
          {cameraRefused && (
            <>
              <Banner tone="warning">{t('mobile.cameraRefused')}</Banner>
              <Button variant="link" label={t('mobile.openSettings')} onPress={() => void Linking.openSettings()} />
            </>
          )}
          <Button variant="link" label={t('common.cancel')} onPress={() => { setChoosing(false); setCameraRefused(false) }} />
        </View>
      )}
      {(problem || error) && <AppText variant="small" tone="danger">{problem ?? error}</AppText>}
    </View>
  )
}

const styles = StyleSheet.create({
  wrap: { gap: space[2] },
  row: { flexDirection: 'row', alignItems: 'center', gap: space[3], padding: space[3], borderRadius: radius.md,
    borderWidth: 1, borderColor: color.border, backgroundColor: color.surface },
  rowError: { borderColor: color.danger, borderWidth: 2 },
  thumb: { width: 72, height: 72, borderRadius: radius.sm, backgroundColor: color.border },
  empty: { alignItems: 'center', justifyContent: 'center', backgroundColor: color.bg, borderWidth: 1, borderStyle: 'dashed', borderColor: color.borderStrong },
  done: { backgroundColor: color.successSubtle, borderStyle: 'solid', borderColor: color.success },
  choose: { gap: space[2], padding: space[3], borderRadius: radius.md, borderWidth: 1, borderColor: color.border, backgroundColor: color.surface },
  source: { flexDirection: 'row', alignItems: 'center', gap: space[3], minHeight: touchTarget, paddingHorizontal: space[2] },
})
