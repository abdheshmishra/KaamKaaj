import NetInfo from '@react-native-community/netinfo'
import { useEffect, useState } from 'react'

/**
 * Whether the phone has a connection. "Unknown" (just started) counts as online so nothing is blocked by mistake;
 * a network failure on a real call still shows its own message.
 */
export function useOnline(): boolean {
  const [online, setOnline] = useState(true)
  useEffect(() => NetInfo.addEventListener((s) => setOnline(s.isConnected !== false)), [])
  return online
}
