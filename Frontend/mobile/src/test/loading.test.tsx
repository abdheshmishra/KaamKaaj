import { QueryClient, QueryClientProvider, useMutation } from '@tanstack/react-query'
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native'
import * as ImagePicker from 'expo-image-picker'
import { useState, type ReactNode } from 'react'
import { bookingsApi } from '../api/bookings'
import { session } from '../api/session'
import { AppText } from '../components/AppText'
import { BusyDialog } from '../components/BusyDialog'
import { Button } from '../components/Button'
import { LoadMore } from '../components/LoadMore'
import { PhotoSlot, type SlotValue } from '../components/PhotoSlot'
import { Screen } from '../components/Screen'

// Lazy loading of long lists, the "Please wait" dialog for actions that must not be interrupted, and upload progress.
jest.mock('expo-image-picker', () => ({
  launchImageLibraryAsync: jest.fn(),
  launchCameraAsync: jest.fn(),
  requestCameraPermissionsAsync: jest.fn(),
  CameraType: { front: 'front', back: 'back' },
}))

let queryClient: QueryClient
const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
beforeEach(() => {
  jest.restoreAllMocks()
  queryClient = new QueryClient({ defaultOptions: { mutations: { networkMode: 'always' } } })
})
afterEach(() => { queryClient.clear(); session.reset() })

it('shows "Please wait" over the app while a blocking action runs, and not for quick or ordinary ones', async () => {
  let finish!: () => void
  function Page() {
    const send = useMutation({ meta: { blocking: 'mobile.busy.sendingBooking' }, mutationFn: () => new Promise<void>((r) => { finish = r }) })
    const save = useMutation({ mutationFn: () => new Promise<void>(() => undefined) })
    return (
      <>
        <Button label="Send" onPress={() => send.mutate()} testID="send" />
        <Button label="Save" onPress={() => save.mutate()} testID="save" />
        <BusyDialog />
      </>
    )
  }
  await render(<Page />, { wrapper })
  await fireEvent.press(screen.getByTestId('save'))
  await act(() => new Promise((r) => setTimeout(r, 500)))
  expect(screen.queryByTestId('busy-dialog')).toBeNull()

  await fireEvent.press(screen.getByTestId('send'))
  expect(screen.queryByTestId('busy-dialog')).toBeNull() // not straight away (no flash for quick saves)
  expect(await screen.findByText('Sending your booking…', {}, { timeout: 2000 })).toBeTruthy()
  expect(screen.getByText('Please keep the app open.')).toBeTruthy()
  await act(async () => { finish() })
  await waitFor(() => expect(screen.queryByTestId('busy-dialog')).toBeNull())
})

it('a long list loads its next page by itself when scrolled near the bottom', async () => {
  const fetchNextPage = jest.fn()
  function List({ fetching }: { fetching: boolean }) {
    const list = { hasNextPage: true, isFetchingNextPage: fetching, fetchNextPage }
    return (
      <Screen title="Bookings" onEndReached={fetching ? undefined : () => void list.fetchNextPage()}>
        <AppText>Row</AppText>
        <LoadMore list={list} />
      </Screen>
    )
  }
  const scrollTo = (y: number) => fireEvent.scroll(screen.getByTestId('screen-scroll'), {
    nativeEvent: { contentOffset: { y }, contentSize: { height: 3000 }, layoutMeasurement: { height: 800 } },
  })
  const view = await render(<List fetching={false} />)
  expect(screen.getByTestId('load-more')).toBeTruthy()
  await scrollTo(100)
  expect(fetchNextPage).not.toHaveBeenCalled()
  await scrollTo(1700)
  expect(fetchNextPage).toHaveBeenCalledTimes(1)

  await view.rerender(<List fetching />)
  expect(screen.getByText('Loading more…')).toBeTruthy()
  expect(screen.queryByTestId('load-more')).toBeNull()
})

it('uploads report how much has gone out, with the token and a request key', async () => {
  const sent: { headers: Record<string, string>; xhr?: FakeXhr } = { headers: {} }
  class FakeXhr {
    status = 0
    responseText = ''
    upload: { onprogress?: (e: { lengthComputable: boolean; loaded: number; total: number }) => void } = {}
    onload?: () => void
    onerror?: () => void
    ontimeout?: () => void
    onabort?: () => void
    open = jest.fn()
    setRequestHeader = (name: string, value: string) => { sent.headers[name] = value }
    getAllResponseHeaders = () => 'content-type: application/json\r\n'
    send = jest.fn(() => { sent.xhr = this })
  }
  Object.defineProperty(globalThis, 'XMLHttpRequest', { value: FakeXhr, configurable: true, writable: true })
  await session.signIn('access-9', new Date(Date.now() + 3_600_000).toISOString(), 'refresh-9')
  const progress: number[] = []

  const result = bookingsApi.upload({ uri: 'file:///a.jpg', name: 'a.jpg', type: 'image/jpeg' }, 'BookingPhoto', (p) => progress.push(p))
  await waitFor(() => expect(sent.xhr).toBeDefined())
  sent.xhr!.upload.onprogress!({ lengthComputable: true, loaded: 50, total: 100 })
  sent.xhr!.status = 201
  sent.xhr!.responseText = JSON.stringify({ uploadId: 'up-7', contentType: 'image/jpeg', sizeBytes: 100 })
  sent.xhr!.onload!()

  await expect(result).resolves.toEqual({ uploadId: 'up-7', contentType: 'image/jpeg', sizeBytes: 100 })
  expect(progress).toEqual([0.5, 1])
  expect(sent.headers.Authorization).toBe('Bearer access-9')
  expect(sent.headers['Idempotency-Key']).toBeTruthy()
})

it('a photo slot shows a progress bar while its photo uploads', async () => {
  let report!: (fraction: number) => void
  let finish!: (v: { uploadId: string; contentType: string; sizeBytes: number }) => void
  jest.spyOn(bookingsApi, 'upload').mockImplementation((_photo, _purpose, onProgress) => {
    report = onProgress!
    return new Promise((r) => { finish = r })
  })
  ;(ImagePicker.launchImageLibraryAsync as jest.Mock).mockResolvedValue({
    canceled: false, assets: [{ uri: 'file:///id.jpg', fileName: 'id.jpg', mimeType: 'image/jpeg', fileSize: 1000, width: 1, height: 1 }],
  })
  function Host() {
    const [value, setValue] = useState<SlotValue>({})
    return <PhotoSlot label="ID front" purpose="KycDocument" value={value} onChange={setValue} testID="id-front" />
  }
  await render(<Host />)
  await fireEvent.press(screen.getByTestId('id-front-choose'))
  await fireEvent.press(screen.getByTestId('id-front-library'))
  await act(async () => { report(0.4) })

  expect(screen.getByTestId('id-front-progress').props.accessibilityValue).toEqual({ min: 0, max: 100, now: 40 })
  await act(async () => { finish({ uploadId: 'kyc-9', contentType: 'image/jpeg', sizeBytes: 1000 }) })
  expect(screen.queryByTestId('id-front-progress')).toBeNull()
  expect(screen.getByText('Photo uploaded')).toBeTruthy()
})
