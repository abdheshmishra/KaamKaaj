import { useLocalSearchParams } from 'expo-router'
import { ChatView } from '../../../chat/ChatView'
import { SignedInOnly } from '../../../components/SignedInOnly'

/** C-26 booking chat (customer app). */
export default function BookingChatScreen() {
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  return <SignedInOnly><ChatView bookingId={bookingId} /></SignedInOnly>
}
