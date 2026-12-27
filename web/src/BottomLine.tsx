import type { ReactNode } from 'react'
import { TryButton } from './account/AccountPanels.tsx'
import { messageOf } from './api/client.ts'
import { useCalendar, useProposal, useSession } from './api/queries.ts'
import type { IsoDate, Month } from './calendar/dates.ts'
import { isApp } from './device/place.ts'
import type { Navigation, View } from './navigation.ts'
import { concerns, mainDay } from './proposal/moves.ts'

interface Props {
  month: Month
  today: IsoDate
  /** What the panel shows, if it is open. */
  view: View | undefined
  navigation: Navigation
}

/** One line under the calendar with the thing that matters most right now. */
export function BottomLine({ month, today, view, navigation }: Props) {
  const session = useSession()
  const isSignedIn = session.data?.user != null
  const calendar = useCalendar(month, isSignedIn)
  const proposal = useProposal(isSignedIn).data

  if (session.isError || (isSignedIn && calendar.isError)) {
    // An app asks nobody else for its calendar. If that did not start, only the whole page can start it again.
    const retry = () => (isApp ? location.reload() : void (session.isError ? session : calendar).refetch())
    return (
      <Line text={isApp ? messageOf(session.error ?? calendar.error) : 'Takvime ulaşılamıyor.'}>
        <button type="button" className="button is-primary" onClick={retry}>Yeniden dene</button>
      </Line>
    )
  }

  if (!session.data) {
    return null
  }

  if (!isSignedIn) {
    return (
      <Line text="Etkinliklerini ve işlerini gir, DayWell işlerini boş saatlerine yerleştirsin.">
        <TryButton today={today} navigation={navigation} />
        <button type="button" className="button is-primary" onClick={() => navigation.show({ name: 'login' })}>Giriş yap</button>
        <button type="button" className="button is-white" onClick={() => navigation.show({ name: 'register' })}>Üye ol</button>
      </Line>
    )
  }

  const day = proposal?.status === 'open' ? mainDay(proposal) : undefined
  const isVisible = view?.name === 'day' && proposal && concerns(proposal, view.date)

  if (day && !isVisible) {
    return (
      <Line text="Takvimin değişti, bazı işler için yeni yer gerekiyor.">
        <button type="button" className="button is-mint" onClick={() => navigation.show({ name: 'day', date: day })}>Öneriye bak</button>
      </Line>
    )
  }

  if (calendar.isSuccess && !calendar.isPlaceholderData && !view && calendar.data.events.length + calendar.data.blocks.length === 0) {
    return (
      <Line text="Takvimin boş. İlk işini ekle, DayWell onu boş bir saatine yerleştirsin.">
        <button type="button" className="button is-mint" onClick={() => navigation.show({ name: 'newTask' })}>İş ekle</button>
      </Line>
    )
  }

  return null
}

const Line = ({ text, children }: { text: string; children: ReactNode }) => (
  <section className="bottom-line" aria-live="polite">
    <p>{text}</p>
    <div>{children}</div>
  </section>
)
