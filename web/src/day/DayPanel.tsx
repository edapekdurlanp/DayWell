import { useMemo, useState } from 'react'
import { send } from '../api/client.ts'
import { useCalendar, useChange, useMoveBlock, useProposal, useSettings } from '../api/queries.ts'
import type { Proposal } from '../api/types.ts'
import { addDays, clock, duration, localTime, longDate, monthOf, type IsoDate, type Now } from '../calendar/dates.ts'
import { suggestedStart } from '../events/eventDraft.ts'
import { concerns } from '../proposal/moves.ts'
import { ProposalCard } from '../proposal/ProposalCard.tsx'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'
import { dayPlan, type DayItem } from './dayPlan.ts'
import { Timeline } from './Timeline.tsx'
import './dayPanel.css'

interface Props {
  date: IsoDate
  now: Now
  isGuest: boolean
  navigation: Navigation
}

export function DayPanel({ date, now, isGuest, navigation }: Props) {
  const calendar = useCalendar(monthOf(date))
  const settings = useSettings().data
  const proposal = useProposal().data ?? null
  const move = useMoveBlock()
  const [appliedId, setAppliedId] = useState<string | null>(null)

  const data = calendar.isPlaceholderData ? undefined : calendar.data
  const items = useMemo(() => (data ? dayPlan(date, data, proposal) : []), [date, data, proposal])

  // A plan can be taken back right after it was applied. Later the card would only be in the way.
  const showsProposal = proposal !== null && concerns(proposal, date) && (proposal.status !== 'applied' || proposal.id === appliedId)
  const newEvent = (start: number) => navigation.open({ name: 'newEvent', date, start })

  function open(item: DayItem) {
    if (item.event) {
      navigation.open({ name: 'event', occurrence: item.event })
    } else if (item.block) {
      navigation.open({ name: 'block', id: item.block.id, date })
    }
  }

  return (
    <Panel title={longDate(date)} leave="Kapat" onLeave={navigation.close}>
      <p className="day-summary">{data ? summary(items, date, now, proposal) : 'Yükleniyor'}</p>

      {settings && (
        <Timeline
          date={date}
          now={now}
          settings={settings}
          items={items}
          onOpen={open}
          onMove={(id, start) => move.mutate({ id, start: localTime(date, start) })}
          onPickHour={newEvent}
        />
      )}

      {showsProposal && (
        <ProposalCard proposal={proposal} date={date} today={now.date} onApply={() => setAppliedId(proposal.id)} />
      )}

      <div className="day-actions">
        {isGuest && date === addDays(now.date, 1) && <TryMeeting date={date} items={items} />}
        <button type="button" className="button" onClick={() => newEvent(suggestedStart(date, now))}>Etkinlik ekle</button>
        <button type="button" className="button" onClick={() => navigation.open({ name: 'newTask' })}>İş ekle</button>
      </div>
    </Panel>
  )
}

function summary(items: DayItem[], date: IsoDate, now: Now, proposal: Proposal | null) {
  const minutes = items
    .filter((item) => !item.event && !item.block?.isTaskCompleted)
    .reduce((sum, item) => sum + item.end - item.start, 0)

  if (minutes === 0) {
    return items.some((item) => item.block?.isTaskCompleted) ? 'Bu günün işleri bitti.' : 'Bu güne yerleştirilmiş iş yok.'
  }

  if (date < now.date) {
    return `Bu güne ${duration(minutes)} iş ayrılmıştı.`
  }

  return proposal?.status === 'open' && concerns(proposal, date)
    ? 'Kesik çizgili bloklar henüz öneri.'
    : `DayWell bu günün boş saatlerine ${duration(minutes)} iş yerleştirdi.`
}

const MEETING = 14 * 60

/** Lets guests see the most interesting part with one click: something comes in and the plan has to change. */
function TryMeeting({ date, items }: { date: IsoDate; items: DayItem[] }) {
  const add = useChange(() => send('POST', '/events', {
    title: 'Toplantı', start: localTime(date, MEETING), end: localTime(date, MEETING + 60),
  }))
  const isTaken = items.some((item) => item.event && item.start < MEETING + 60 && item.end > MEETING)
  const isPlanned = items.some((item) => item.block && item.start < MEETING + 60 && item.end > MEETING)

  return isPlanned && !isTaken && (
    <button type="button" className="button is-primary" disabled={add.isPending} onClick={() => add.mutate()}>
      Saat {clock(MEETING)} için toplantı ekle
    </button>
  )
}
