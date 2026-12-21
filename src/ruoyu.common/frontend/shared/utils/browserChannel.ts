// Cross-tab hints are optional. Some browsers expose the API but deny its use.
type ChannelName = 'browser-session' | 'agent-context'

export function openBrowserChannel(name: ChannelName) {
  try {
    return new BroadcastChannel(name)
  } catch {
    return null
  }
}

export function notifyBrowserChannel(name: ChannelName) {
  const channel = openBrowserChannel(name)
  if (!channel) return
  try {
    channel.postMessage('changed')
  } catch {
    // Other tabs can resynchronize on their next selection or login.
  } finally {
    channel.close()
  }
}
