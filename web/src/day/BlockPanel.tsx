import { useState } from 'react'
import { send } from '../api/client.ts'
import { useCalendar, useChange, useMoveBlock, useTasks } from '../api/queries.ts'
import type { Block } from '../api/types.ts'
import { dateOf, duration, localTime, longDate, monthOf, relativeDate, type IsoDate, type Now } from '../calendar/dates.ts'
import { Field, Form } from '../ui/form.tsx'
import { notify } from '../ui/notices.ts'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'

interface Props {
  id: string
  date: IsoDate
  now: Now
  navigation: Navigation
}

/** What can be done with one planned piece of a task. */
export function BlockPanel({ id, date, now, navigation }: Props) {
  const block = useCalendar(monthOf(date)).data?.blocks.find((candidate) => candidate.id === id)

  return (
    <Panel title={block?.title ?? 'İş'} leave="Geri" onLeave={navigation.back}>
      {block ? <BlockDetails block={block} now={now} navigation={navigation} /> : <p>Bu blok artık planda yok.</p>}
    </Panel>
  )
}

function BlockDetails({ block, now, navigation }: { block: Block; now: Now; navigation: Navigation }) {
  const task = useTasks().data?.find((candidate) => candidate.id === block.taskId)
  const change = useChange((run: () => Promise<void>) => run(), { onDone: navigation.back })
  const hasStarted = block.start <= localTime(now.date, now.minutes)

  const complete = () => send('PUT', `/tasks/${block.taskId}/completion`).then(() => notify(`${block.title} bitti.`))
  const discard = () => send('DELETE', `/blocks/${block.id}`).then(() => notify('Bu süre yeniden planlandı.'))

  const button = (label: string, run: () => Promise<void>, className = '') => (
    <button type="button" className={`button ${className}`} disabled={change.isPending} onClick={() => change.mutate(run)}>{label}</button>
  )

  return (
    <>
      <p>{longDate(dateOf(block.start))}, {block.start.slice(11)} – {block.end.slice(11)}</p>

      {block.isTaskCompleted ? (
        <>
          <p>Bu iş bitti.</p>
          <div className="form-actions">
            {button('Bitmedi olarak işaretle', () => send('DELETE', `/tasks/${block.taskId}/completion`))}
          </div>
        </>
      ) : (
        <>
          <div className="form-actions">
            {button('İş bitti', complete, 'is-mint')}
            {hasStarted && button('Yapamadım', discard)}
          </div>

          <MoveForm block={block} now={now} navigation={navigation} />

          {block.isPinned && (
            <>
              <h3>Sabit blok</h3>
              <p>Bu bloğu sen taşıdın, DayWell yerinden oynatmaz.</p>
              <div className="form-actions">{button('Sabitlemeyi kaldır', () => send('DELETE', `/blocks/${block.id}/pin`))}</div>
            </>
          )}

          {task && (
            <>
              <h3>İşin tamamı</h3>
              <p>{duration(task.minutes)}, son gün {relativeDate(task.deadline, now.date)}</p>
              <div className="form-actions">
                <button type="button" className="button" onClick={() => navigation.open({ name: 'task', id: task.id })}>İşi düzenle</button>
              </div>
            </>
          )}
        </>
      )}
    </>
  )
}

/** Blocks begin at a quarter of an hour. */
const QUARTER = 15 * 60

function MoveForm({ block, now, navigation }: { block: Block; now: Now; navigation: Navigation }) {
  const [date, setDate] = useState(dateOf(block.start))
  const [time, setTime] = useState(block.start.slice(11))
  const move = useMoveBlock({ showsErrors: true, onDone: () => navigation.show({ name: 'day', date }) })

  return (
    <>
      <h3>Başka saate al</h3>
      <Form
        submit="Taşı"
        isBusy={move.isPending}
        error={move.error}
        onSubmit={() => move.mutate({ id: block.id, start: `${date}T${time}` })}
      >
        <div className="form-row">
          <Field label="Gün"><input type="date" required min={now.date} value={date} onChange={(e) => setDate(e.target.value)} /></Field>
          <Field label="Başlangıç"><input type="time" required step={QUARTER} value={time} onChange={(e) => setTime(e.target.value)} /></Field>
        </div>
      </Form>
    </>
  )
}
