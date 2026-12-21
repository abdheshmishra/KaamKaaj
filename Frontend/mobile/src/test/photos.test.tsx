import { fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import * as ImagePicker from 'expo-image-picker'
import { useState } from 'react'
import { bookingsApi } from '../api/bookings'
import { PhotoPicker } from '../components/PhotoPicker'
import { photosReady, type PickedPhoto } from '../lib/photos'

jest.mock('expo-image-picker', () => ({
  launchImageLibraryAsync: jest.fn(),
  launchCameraAsync: jest.fn(),
  requestCameraPermissionsAsync: jest.fn(),
}))
const picker = ImagePicker as jest.Mocked<typeof ImagePicker>

let latest: PickedPhoto[] = []
function Host() {
  const [photos, setPhotos] = useState<PickedPhoto[]>([])
  const change = (next: PickedPhoto[]) => { latest = next; setPhotos(next) }
  return <PhotoPicker label="Photos" photos={photos} onChange={change} purpose="BookingPhoto" />
}
const asset = (name: string, mimeType: string, fileSize: number) =>
  ({ uri: `file:///${name}`, fileName: name, mimeType, fileSize, width: 10, height: 10 }) as ImagePicker.ImagePickerAsset

beforeEach(() => { jest.restoreAllMocks(); jest.clearAllMocks(); latest = [] })

it('uploads chosen photos straight away and only allows sending once they are done', async () => {
  let finish!: (v: { uploadId: string; contentType: string; sizeBytes: number }) => void
  const upload = jest.spyOn(bookingsApi, 'upload').mockImplementation(() => new Promise((r) => { finish = r }))
  picker.launchImageLibraryAsync.mockResolvedValue({ canceled: false, assets: [asset('tap.jpg', 'image/jpeg', 200_000)] })
  await render(<Host />)
  await fireEvent.press(screen.getByTestId('add-photos'))
  await fireEvent.press(screen.getByTestId('photo-library'))
  expect(await screen.findByText('Uploading…')).toBeTruthy()
  expect(upload).toHaveBeenCalledWith({ uri: 'file:///tap.jpg', name: 'tap.jpg', type: 'image/jpeg' }, 'BookingPhoto')
  expect(photosReady(latest)).toBe(false)
  finish({ uploadId: 'up-1', contentType: 'image/jpeg', sizeBytes: 200_000 })
  await waitFor(() => expect(photosReady(latest)).toBe(true))
  expect(latest[0].uploadId).toBe('up-1')
})

it('turns away photos over 8 MB without uploading them', async () => {
  const upload = jest.spyOn(bookingsApi, 'upload')
  picker.launchImageLibraryAsync.mockResolvedValue({ canceled: false, assets: [asset('big.jpg', 'image/jpeg', 9 * 1024 * 1024)] })
  await render(<Host />)
  await fireEvent.press(screen.getByTestId('add-photos'))
  await fireEvent.press(screen.getByTestId('photo-library'))
  expect(await screen.findByText('This photo is larger than 8 MB.')).toBeTruthy()
  expect(upload).not.toHaveBeenCalled()
  expect(latest).toHaveLength(0)
})

it('asks for the camera only when the customer chooses it, and offers settings when refused', async () => {
  picker.requestCameraPermissionsAsync.mockResolvedValue({ granted: false } as ImagePicker.CameraPermissionResponse)
  await render(<Host />)
  await fireEvent.press(screen.getByTestId('add-photos'))
  expect(picker.requestCameraPermissionsAsync).not.toHaveBeenCalled()
  await fireEvent.press(screen.getByTestId('photo-camera'))
  expect(await screen.findByText('Open settings')).toBeTruthy()
  expect(picker.launchCameraAsync).not.toHaveBeenCalled()
})
