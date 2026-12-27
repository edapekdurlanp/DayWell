import { daysBetween, type IsoDate } from './dates.ts'

const FIXED: Record<string, string> = {
  '01-01': 'Yılbaşı',
  '04-23': 'Çocuk Bayramı',
  '05-01': 'Emek Günü',
  '05-19': 'Gençlik Bayramı',
  '07-15': 'Demokrasi Günü',
  '08-30': 'Zafer Bayramı',
  '10-29': 'Cumhuriyet Bayramı',
}

/**
 * First days of the religious holidays, which follow the moon.
 * Source: Diyanet İşleri Başkanlığı, https://vakithesaplama.diyanet.gov.tr
 */
const MOVING = [
  {
    name: 'Ramazan Bayramı',
    days: 3,
    from: ['2026-03-20', '2027-03-09', '2028-02-26', '2029-02-14', '2030-02-04', '2031-01-24'],
  },
  {
    name: 'Kurban Bayramı',
    days: 4,
    from: ['2026-05-27', '2027-05-16', '2028-05-05', '2029-04-24', '2030-04-13', '2031-04-02'],
  },
]

export function holidayOn(date: IsoDate): string | undefined {
  const moving = MOVING.find(({ days, from }) =>
    from.some((first) => {
      const day = daysBetween(first, date)
      return day >= 0 && day < days
    }),
  )

  return FIXED[date.slice(5)] ?? moving?.name
}
