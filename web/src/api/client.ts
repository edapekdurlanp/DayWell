export class ApiError extends Error {
  readonly status: number
  readonly code: string
  /** The parts of the request that were not accepted. */
  readonly fields: string[]

  constructor(status: number, code: string, fields: string[] = []) {
    super(code)
    this.status = status
    this.code = code
    this.fields = fields
  }
}

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

export async function send<T = void>(method: Method, path: string, body?: unknown): Promise<T> {
  let response: Response

  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'offline')
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { code?: string; errors?: object } | null
    throw new ApiError(response.status, problem?.code ?? 'unexpected', Object.keys(problem?.errors ?? {}))
  }

  return (response.status === 204 ? undefined : await response.json()) as T
}

const MESSAGES: Record<string, string> = {
  offline: 'Sunucuya ulaşılamıyor. Bağlantını kontrol edip yeniden dene.',
  signed_out: 'Oturumun kapanmış. Yeniden giriş yap.',
  wrong_credentials: 'E-posta ya da şifre yanlış.',
  wrong_password: 'Şifre yanlış.',
  locked_out: 'Çok fazla hatalı deneme oldu. Beş dakika sonra yeniden dene.',
  too_many_requests: 'Kısa sürede çok fazla deneme oldu. Biraz sonra yeniden dene.',
  email_taken: 'Bu adresle açılmış bir hesap var. Giriş yapmayı dene.',
  link_expired: 'Bu bağlantının süresi dolmuş ya da daha önce kullanılmış. Yenisini iste.',
  not_found: 'Bu kayıt artık yok.',
  limit_reached: 'Takvimin dolu. Yeni kayıt için eskilerden bazılarını sil.',
  deadline_out_of_range: 'Son gün, bugün ile bir yıl sonrası arasında olmalı.',
  time_has_passed: 'Bu saat geçti. Daha ileri bir saat seç.',
  block_not_started: 'Bu saat henüz gelmedi.',
  proposal_outdated: 'Takvim bu arada değişti. Güncel öneriye bak.',
  invalid_request: 'Girdiğin bilgilerden biri geçerli değil.',
}

/** What to say about fields that the browser does not check itself. */
const FIELD_MESSAGES: Record<string, string> = {
  title: 'Başlık boş olamaz.',
  email: 'E-posta adresi geçerli değil.',
  password: 'Şifre en az 8 karakter olmalı.',
  dayEnd: 'Gün bitişi, gün başlangıcından sonra olmalı.',
  breakEnd: 'Aranın bitişi, başlangıcından sonra olmalı.',
  planDays: 'İş yapılan en az bir gün seç.',
  start: 'Bu tarih takvimin dışında kalıyor.',
  deadline: 'Bu tarih takvimin dışında kalıyor.',
  'repeat.until': 'Son gün takvimin dışında kalıyor.',
}

export function messageOf(error: unknown) {
  const known = error instanceof ApiError
    && (error.fields.map((field) => FIELD_MESSAGES[field]).find(Boolean) ?? MESSAGES[error.code])

  return known || 'Beklenmeyen bir hata oldu. Biraz sonra yeniden dene.'
}
