import { useTranslation } from 'react-i18next'
import { useSession } from '../../api/session'
import { MessagesList } from '../../chat/MessagesList'
import { Screen } from '../../components/Screen'
import { SignInCard } from '../../components/SignInCard'

/** C-29 Messages tab of the customer app. */
export default function CustomerMessages() {
  const { t } = useTranslation()
  const { status } = useSession()
  if (status === 'signedOut') {
    return <Screen title={t('chat.listTitle')}><SignInCard message={t('chat.signIn')} /></Screen>
  }
  return <MessagesList side="customer" />
}
