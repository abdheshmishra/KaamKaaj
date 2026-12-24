import { Linking } from 'react-native'
import { webBase } from '../api/config'

/** The help pages and legal texts live on the website (D-130); the apps open them in the browser. */
export type HelpTopic = 'terms' | 'privacy' | 'provider-agreement'

export function helpUrl(topic?: HelpTopic) {
  return `${webBase}/help${topic ? `/${topic}` : ''}`
}

export function openHelp(topic?: HelpTopic) {
  void Linking.openURL(helpUrl(topic))
}
