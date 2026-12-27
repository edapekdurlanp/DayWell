import { messageOf, send } from './api/client.ts'
import { queryClient } from './api/queryClient.ts'
import { START } from './device/place.ts'
import type { View } from './navigation.ts'
import { notify } from './ui/notices.ts'

/**
 * Follows a link from one of our mails. The address is replaced right away, so a token stays neither
 * in the history nor on the screen.
 */
export function openAddress(): View | null {
  const { pathname, search } = window.location
  const query = new URLSearchParams(search)
  window.history.replaceState(null, '', START)

  const [user, token, date] = [query.get('user'), query.get('token'), query.get('gun')]

  if (user && token && pathname === '/eposta-onay') {
    void confirmEmail(user, token)
  } else if (user && token && pathname === '/sifre-yenile') {
    return { name: 'newPassword', user, token }
  }

  return date && isDate(date) ? { name: 'day', date } : null
}

const isDate = (text: string) => /^20\d\d-\d\d-\d\d$/.test(text) && !Number.isNaN(Date.parse(text))

async function confirmEmail(user: string, token: string) {
  try {
    await send('POST', '/account/confirm-email', { user, token })
    await queryClient.invalidateQueries({ queryKey: ['session'] })
    notify('E-posta adresin onaylandı.')
  } catch (error) {
    notify(messageOf(error))
  }
}
