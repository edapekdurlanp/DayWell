import { useState, type ReactNode } from 'react'
import { useMutation } from '@tanstack/react-query'
import { send } from '../api/client.ts'
import { useAccountChange } from '../api/queries.ts'
import { addDays, browserTimeZone, type IsoDate } from '../calendar/dates.ts'
import { isApp } from '../device/place.ts'
import { Field, Form } from '../ui/form.tsx'
import { notify } from '../ui/notices.ts'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'

interface Props {
  /** Without a mail provider there is no way to send a link for a new password. */
  sendsEmail: boolean
  navigation: Navigation
}

interface LoginProps extends Props {
  today: IsoDate
  /** Missing when the form takes the place of a view that needs a user. That view then appears by itself. */
  onDone?(): void
}

interface Credentials {
  email: string
  password: string
}

const EMPTY: Credentials = { email: '', password: '' }

export function Login({ sendsEmail, today, navigation, onDone }: LoginProps) {
  const [input, setInput] = useState(EMPTY)
  const login = useAccountChange(
    (credentials: Credentials) => send('POST', '/account/login', credentials), { showsErrors: true, onDone },
  )

  return (
    <Panel title="Giriş yap" leave="Kapat" onLeave={navigation.close}>
      <Form
        submit="Giriş yap" isBusy={login.isPending} error={login.error}
        onSubmit={() => login.mutate(input)}
        actions={sendsEmail && <LinkTo to="forgotPassword" navigation={navigation}>Şifremi unuttum</LinkTo>}
      >
        <CredentialFields input={input} onChange={setInput} />
      </Form>

      <h3>Hesabın yok mu?</h3>
      <div className="form-actions">
        {!isApp && <TryButton today={today} navigation={navigation} />}
        <button type="button" className="button" onClick={() => navigation.show({ name: 'register' })}>Üye ol</button>
      </div>
    </Panel>
  )
}

export function Register({ sendsEmail, navigation }: Props) {
  const [input, setInput] = useState(EMPTY)
  const register = useAccountChange(
    (credentials: Credentials) => send('POST', '/account/register', { ...credentials, timeZone: browserTimeZone() }),
    {
      showsErrors: true,
      onDone() {
        navigation.close()
        notify(sendsEmail ? `Hoş geldin! ${input.email} adresine bir onay bağlantısı gönderdik.` : 'Hoş geldin!')
      },
    },
  )

  return (
    <Panel title="Üye ol" leave="Kapat" onLeave={navigation.close}>
      <Form
        submit="Üye ol" isBusy={register.isPending} error={register.error}
        onSubmit={() => register.mutate(input)}
        actions={<LinkTo to="login" navigation={navigation}>Zaten üyeyim</LinkTo>}
      >
        <CredentialFields input={input} onChange={setInput} isNew />
      </Form>
    </Panel>
  )
}

export function ForgotPassword({ navigation }: { navigation: Navigation }) {
  const [email, setEmail] = useState('')
  const request = useMutation({
    mutationFn: () => send('POST', '/account/forgot-password', { email }),
    meta: { showsErrors: true },
  })

  return (
    <Panel title="Yeni şifre iste" leave="Geri" onLeave={navigation.back}>
      {request.isSuccess
        ? <output>Bu adresle bir hesap varsa bağlantıyı gönderdik. Gelen kutuna bak.</output>
        : (
          <Form submit="Bağlantı gönder" isBusy={request.isPending} error={request.error} onSubmit={() => request.mutate()}>
            <EmailField value={email} onChange={setEmail} />
          </Form>
        )}
    </Panel>
  )
}

interface NewPasswordProps {
  user: string
  token: string
  navigation: Navigation
  onDone(): void
}

export function NewPassword({ user, token, navigation, onDone }: NewPasswordProps) {
  const [password, setPassword] = useState('')
  const reset = useMutation({
    mutationFn: () => send('POST', '/account/reset-password', { user, token, password }),
    meta: { showsErrors: true },
    onSuccess() {
      onDone()
      notify('Şifren değişti.')
    },
  })

  return (
    <Panel title="Yeni şifre belirle" leave="Vazgeç" onLeave={navigation.close}>
      <Form submit="Kaydet" isBusy={reset.isPending} error={reset.error} onSubmit={() => reset.mutate()}>
        <PasswordField value={password} onChange={setPassword} isNew isFirst />
      </Form>
    </Panel>
  )
}

/** Opens a calendar with sample data. Tomorrow is its most interesting day. */
export function TryButton({ today, navigation }: { today: IsoDate; navigation: Navigation }) {
  const demo = useAccountChange(
    () => send('POST', '/account/demo', { timeZone: browserTimeZone() }),
    { onDone: () => navigation.show({ name: 'day', date: addDays(today, 1) }) },
  )

  return (
    <button type="button" className="button is-mint" disabled={demo.isPending} onClick={() => demo.mutate()}>Üye olmadan dene</button>
  )
}

function CredentialFields({ input, onChange, isNew }: { input: Credentials; onChange(input: Credentials): void; isNew?: boolean }) {
  return (
    <>
      <EmailField value={input.email} onChange={(email) => onChange({ ...input, email })} />
      <PasswordField value={input.password} onChange={(password) => onChange({ ...input, password })} isNew={isNew} />
    </>
  )
}

interface TextFieldProps {
  value: string
  onChange(value: string): void
}

function EmailField({ value, onChange }: TextFieldProps) {
  return (
    <Field label="E-posta">
      <input data-start type="email" required maxLength={254} autoComplete="username" value={value} onChange={(e) => onChange(e.target.value)} />
    </Field>
  )
}

export function PasswordField({ value, onChange, isNew, isFirst }: TextFieldProps & { isNew?: boolean; isFirst?: boolean }) {
  return (
    <Field label="Şifre" hint={isNew ? 'En az 8 karakter.' : undefined}>
      <input
        data-start={isFirst || undefined} type="password" required minLength={isNew ? 8 : undefined} maxLength={128}
        autoComplete={isNew ? 'new-password' : 'current-password'} value={value} onChange={(e) => onChange(e.target.value)}
      />
    </Field>
  )
}

interface LinkProps {
  to: 'login' | 'register' | 'forgotPassword'
  navigation: Navigation
  children: ReactNode
}

const LinkTo = ({ to, navigation, children }: LinkProps) => (
  <button type="button" className="link" onClick={() => (to === 'forgotPassword' ? navigation.open : navigation.show)({ name: to })}>
    {children}
  </button>
)
