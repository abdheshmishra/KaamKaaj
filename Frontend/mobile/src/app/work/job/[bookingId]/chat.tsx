import { useLocalSearchParams } from 'expo-router'
import { ChatView } from '../../../../chat/ChatView'
import { SignedInOnly } from '../../../../components/SignedInOnly'

/** P-13 job chat (provider app). */
export default function JobChatScreen() {
  const { bookingId } = useLocalSearchParams<{ bookingId: string }>()
  return <SignedInOnly><ChatView bookingId={bookingId} /></SignedInOnly>
}
