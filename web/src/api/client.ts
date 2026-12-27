import { isApp } from '../device/place.ts'
import { ApiError, request, type Method } from './http.ts'

export { ApiError } from './http.ts'

/** Asks for something. A page of the website asks the server, an app asks the calendar that it keeps on the device. */
export async function send<T = void>(method: Method, path: string, body?: unknown): Promise<T> {
  if (isApp) {
    const { askDevice } = await import('../device/connection.ts')
    return askDevice<T>(method, path, body)
  }

  return request<T>(method, path, { body })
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
  unsent_changes: 'Bazı değişikliklerin henüz hesabına ulaşmadı. İnternete bağlanıp yeniden dene.',
  other_account: 'Bu cihazda önceki hesabın gönderilmemiş değişiklikleri var. O hesaba giriş yap ya da Ayarlar’dan çıkış yap.',
  engine_failed: 'Takvim bu cihazda başlatılamadı. Cihazının yazılımını güncelleyip yeniden dene.',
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
