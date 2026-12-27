import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { ApiError, send } from '../api/client.ts'
import { useAccountChange, useChange, useRefreshSession, useSettings } from '../api/queries.ts'
import type { Session, Settings, User } from '../api/types.ts'
import { PasswordField } from '../account/AccountPanels.tsx'
import { Field, Form, WeekdayPicker } from '../ui/form.tsx'
import { notify } from '../ui/notices.ts'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'

interface Props {
  session: Session & { user: User }
  navigation: Navigation
}

export function SettingsPanel({ session, navigation }: Props) {
  const settings = useSettings().data
  const { user } = session
  const Account = user.isGuest ? GuestAccount : user.email ? MemberAccount : NoAccount

  return (
    <Panel title="Ayarlar" leave="Kapat" onLeave={navigation.close}>
      {settings && <SettingsForm initial={settings} />}
      <h3>Hesap</h3>
      <Account session={session} navigation={navigation} />
    </Panel>
  )
}

function SettingsForm({ initial }: { initial: Settings }) {
  const [draft, setDraft] = useState(initial)
  const refreshSession = useRefreshSession()
  const save = useChange((settings: Settings) => send('PUT', '/settings', settings), {
    showsErrors: true,
    onDone() {
      // The session knows the time zone too, and "now" depends on it.
      void refreshSession()
      notify('Ayarların kaydedildi.')
    },
  })
  const change = (changes: Partial<Settings>) => setDraft({ ...draft, ...changes })

  return (
    <Form submit="Kaydet" isBusy={save.isPending} error={save.error} onSubmit={() => save.mutate(draft)}>
      <p>DayWell işleri yalnızca bu saatlere yerleştirir.</p>

      <div className="form-row">
        <Field label="Gün başlangıcı">
          <input type="time" required value={draft.dayStart} onChange={(e) => change({ dayStart: e.target.value })} />
        </Field>
        <Field label="Gün bitişi" hint={draft.dayEnd === '00:00' ? 'Gece yarısı.' : undefined}>
          <input type="time" required value={draft.dayEnd} onChange={(e) => change({ dayEnd: e.target.value })} />
        </Field>
      </div>

      <label className="check">
        <input
          type="checkbox" checked={draft.breakStart !== null}
          onChange={(e) => change(e.target.checked ? { breakStart: '12:00', breakEnd: '13:00' } : { breakStart: null, breakEnd: null })}
        />
        Öğle arasını boş bırak
      </label>

      {draft.breakStart !== null && draft.breakEnd !== null && (
        <div className="form-row">
          <Field label="Ara başlangıcı">
            <input type="time" required value={draft.breakStart} onChange={(e) => change({ breakStart: e.target.value })} />
          </Field>
          <Field label="Ara bitişi">
            <input type="time" required value={draft.breakEnd} onChange={(e) => change({ breakEnd: e.target.value })} />
          </Field>
        </div>
      )}

      <WeekdayPicker legend="İş yapılan günler" value={draft.planDays} onChange={(planDays) => change({ planDays })} />

      <Field label="Saat dilimi">
        <select value={draft.timeZone} onChange={(e) => change({ timeZone: e.target.value })}>
          {timeZones(draft.timeZone).map((zone) => <option key={zone} value={zone}>{zone.replaceAll('_', ' ')}</option>)}
        </select>
      </Field>
    </Form>
  )
}

/** Some servers know zones that this browser does not list. */
const timeZones = (current: string) => [...new Set([current, ...Intl.supportedValuesOf('timeZone')])].toSorted()

/** Only in an app: the calendar is on this device and nowhere else. */
function NoAccount({ navigation }: Props) {
  return (
    <>
      <p>
        Takvimin yalnızca bu cihazda duruyor. Giriş yaparsan diğer cihazlarında da görünür.
        Buraya eklediklerin hesabına taşınır.
      </p>
      <div className="form-actions">
        <button type="button" className="button is-primary" onClick={() => navigation.open({ name: 'login' })}>Giriş yap</button>
        <button type="button" className="button" onClick={() => navigation.open({ name: 'register' })}>Üye ol</button>
      </div>
    </>
  )
}

function GuestAccount({ navigation }: Props) {
  const leave = useAccountChange(() => send('POST', '/account/logout'), { onDone: navigation.close })

  return (
    <>
      <p>Bu bir deneme takvimi, bir gün sonra silinir. Üye olursan kendi boş takvimin açılır.</p>
      <div className="form-actions">
        <button type="button" className="button is-primary" onClick={() => navigation.open({ name: 'register' })}>Üye ol</button>
        <button type="button" className="button" disabled={leave.isPending} onClick={() => leave.mutate()}>
          Denemeyi bitir
        </button>
      </div>
    </>
  )
}

function MemberAccount({ session: { user, sendsEmail, app }, navigation }: Props) {
  const logout = useAccountChange((force: boolean) => send('POST', '/account/logout', { force }), { onDone: navigation.close })
  const hasUnsent = app && app.unsent > 0
  const wouldLose = hasUnsent && logout.error instanceof ApiError && logout.error.code === 'unsent_changes'
  const resend = useMutation({
    mutationFn: () => send('POST', '/account/resend-confirmation'),
    onSuccess: () => notify(`Onay bağlantısını ${user.email} adresine yeniden gönderdik.`),
  })

  return (
    <>
      <p>{user.email}</p>
      {app?.isSignedOut
        ? <p>Bu hesabın oturumu kapanmış. Takvimin bu cihazda duruyor, ama yeniden giriş yapana kadar diğer cihazlarınla eşitlenmez.</p>
        : hasUnsent && <p>{app.unsent} değişiklik henüz hesabına ulaşmadı. İnternet bağlantısı olunca kendiliğinden gönderilir.</p>}
      {sendsEmail && !user.isEmailConfirmed && !app?.isSignedOut && (
        <p>
          Bu adresi henüz onaylamadın, hatırlatmalar onaydan sonra gelir.{' '}
          <button type="button" className="link" disabled={resend.isPending} onClick={() => resend.mutate()}>Bağlantıyı yeniden gönder</button>
        </p>
      )}
      <div className="form-actions">
        {app?.isSignedOut && (
          <button type="button" className="button is-primary" onClick={() => navigation.open({ name: 'login' })}>Giriş yap</button>
        )}
        {wouldLose
          ? <button type="button" className="button is-danger" disabled={logout.isPending} onClick={() => logout.mutate(true)}>Göndermeden çık</button>
          : <button type="button" className="button" disabled={logout.isPending} onClick={() => logout.mutate(false)}>Çıkış yap</button>}
      </div>
      {!app?.isSignedOut && <DeleteAccount navigation={navigation} />}
    </>
  )
}

function DeleteAccount({ navigation }: { navigation: Navigation }) {
  const [password, setPassword] = useState('')
  const remove = useAccountChange(() => send('DELETE', '/account', { password }), {
    showsErrors: true,
    onDone() {
      navigation.close()
      notify('Hesabın ve takvimindeki her şey silindi.')
    },
  })

  return (
    <details className="danger">
      <summary>Hesabı sil</summary>
      <p>Takvimindeki her şey kalıcı olarak silinir. Onaylamak için şifreni yaz.</p>
      <Form submit="Hesabı kalıcı olarak sil" isBusy={remove.isPending} error={remove.error} onSubmit={() => remove.mutate()}>
        <PasswordField value={password} onChange={setPassword} />
      </Form>
    </details>
  )
}
