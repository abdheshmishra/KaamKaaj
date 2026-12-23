import { MessagesList } from '../../chat/MessagesList'

/** Messages tab of the provider app (the provider twin of C-29). */
export default function ProviderMessages() {
  return <MessagesList side="provider" />
}
