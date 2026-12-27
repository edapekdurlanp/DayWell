import { ForgotPassword, Login, NewPassword, Register } from './account/AccountPanels.tsx'
import type { Session, User } from './api/types.ts'
import type { Now } from './calendar/dates.ts'
import { BlockPanel } from './day/BlockPanel.tsx'
import { DayPanel } from './day/DayPanel.tsx'
import { EditEvent, NewEvent } from './events/EventPanels.tsx'
import type { Navigation, View } from './navigation.ts'
import { SettingsPanel } from './settings/SettingsPanel.tsx'
import { EditTask, NewTask, TaskList } from './tasks/TaskPanels.tsx'

interface Props {
  view: View
  session: Session
  now: Now
  navigation: Navigation
}

export function PanelContent({ view, session, now, navigation }: Props) {
  const { user, sendsEmail } = session
  const shared = { now, today: now.date, sendsEmail, navigation }

  switch (view.name) {
    case 'login':
      return <Login {...shared} onDone={navigation.close} />
    case 'register':
      return <Register {...shared} />
    case 'forgotPassword':
      return <ForgotPassword {...shared} />
    case 'newPassword':
      return <NewPassword {...view} {...shared} onDone={user ? navigation.close : () => navigation.show({ name: 'login' })} />
  }

  if (!user) {
    return <Login {...shared} />
  }

  const reminderHint = sendsEmail ? hintFor(user) : null

  switch (view.name) {
    case 'day':
      return <DayPanel {...view} {...shared} isGuest={user.isGuest} />
    case 'block':
      return <BlockPanel {...view} {...shared} />
    case 'newEvent':
      return <NewEvent {...view} {...shared} reminderHint={reminderHint} />
    case 'event':
      return <EditEvent {...view} {...shared} reminderHint={reminderHint} />
    case 'newTask':
      return <NewTask {...shared} />
    case 'task':
      return <EditTask {...view} {...shared} />
    case 'tasks':
      return <TaskList {...shared} />
    case 'settings':
      return <SettingsPanel navigation={navigation} session={{ ...session, user }} />
  }
}

function hintFor(user: User) {
  if (user.isGuest) {
    return 'Hatırlatmalar e-postayla gelir, bunun için üye olman gerekir.'
  }

  // Only in an app, which can be used without an account.
  if (!user.email) {
    return 'Hatırlatmalar e-postayla gelir, bunun için Ayarlar’dan giriş yapman gerekir.'
  }

  return user.isEmailConfirmed ? `${user.email} adresine gelir.` : 'E-posta adresini onayladıktan sonra gelmeye başlar.'
}
