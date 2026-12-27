import { send } from '../api/client.ts'
import { useChange, useTasks } from '../api/queries.ts'
import type { Task, TaskDetails } from '../api/types.ts'
import { addDays, dateOf, duration, longDate, relativeDate, type IsoDate } from '../calendar/dates.ts'
import { notify } from '../ui/notices.ts'
import { Panel } from '../ui/Panel.tsx'
import type { Navigation } from '../navigation.ts'
import { TaskForm } from './TaskForm.tsx'
import './tasks.css'

interface Props {
  today: IsoDate
  navigation: Navigation
}

export function NewTask({ today, navigation }: Props) {
  function show(task: Task) {
    if (task.nextStart) {
      navigation.show({ name: 'day', date: dateOf(task.nextStart) })
    } else {
      navigation.show({ name: 'tasks' })
      notify(`${task.title} için son güne kadar boş yer yok.`)
    }
  }

  return (
    <Panel title="Yeni iş" leave="Vazgeç" onLeave={navigation.back}>
      <TaskForm
        initial={{ title: '', minutes: 60, deadline: addDays(today, 7), priority: 'normal' }}
        today={today}
        submit="Ekle ve yerleştir"
        save={(task) => send<Task>('POST', '/tasks', task)}
        onSaved={show}
      />
    </Panel>
  )
}

export function EditTask({ id, today, navigation }: Props & { id: string }) {
  const task = useTasks().data?.find((candidate) => candidate.id === id)

  return (
    <Panel title={task?.title ?? 'İş'} leave="Geri" onLeave={navigation.back}>
      {task && (
        <TaskForm
          initial={detailsOf(task)}
          today={today}
          submit="Kaydet"
          save={(details) => send('PUT', `/tasks/${id}`, details)}
          remove={() => send('DELETE', `/tasks/${id}`)}
          onSaved={navigation.back}
          onRemoved={() => navigation.show({ name: 'tasks' })}
        />
      )}
    </Panel>
  )
}

const detailsOf = ({ title, minutes, deadline, priority }: Task): TaskDetails => ({ title, minutes, deadline, priority })

export function TaskList({ today, navigation }: Props) {
  const tasks = useTasks().data
  const open = tasks?.filter((task) => !task.isCompleted) ?? []
  const completed = tasks?.filter((task) => task.isCompleted) ?? []

  return (
    <Panel title="İşler" leave="Kapat" onLeave={navigation.close}>
      {tasks && open.length === 0 && <p>Bekleyen iş yok. Yapacaklarını ekle, DayWell boş saatlerine yerleştirsin.</p>}

      <ul className="tasks">
        {open.map((task) => <OpenTask key={task.id} task={task} today={today} navigation={navigation} />)}
      </ul>

      <div className="form-actions">
        <button type="button" className="button is-primary" onClick={() => navigation.open({ name: 'newTask' })}>İş ekle</button>
      </div>

      {completed.length > 0 && (
        <details className="completed">
          <summary>Bitenler ({completed.length})</summary>
          <ul className="tasks">{completed.map((task) => <CompletedTask key={task.id} task={task} />)}</ul>
        </details>
      )}
    </Panel>
  )
}

function OpenTask({ task, today, navigation }: { task: Task } & Props) {
  const complete = useChange(() => send('PUT', `/tasks/${task.id}/completion`), {
    onDone: () => notify(`${task.title} bitti. Bitenler listesinden geri alabilirsin.`),
  })

  return (
    <li>
      <button type="button" className="task" onClick={() => navigation.open({ name: 'task', id: task.id })}>
        <b>{task.title}</b>
        <span>{duration(task.minutes)}, son gün {relativeDate(task.deadline, today)}</span>
        <PlanState task={task} today={today} />
      </button>
      <button
        type="button"
        className="button is-mint is-quiet"
        aria-label={`${task.title} bitti`}
        disabled={complete.isPending}
        onClick={() => complete.mutate()}
      >
        Bitti
      </button>
    </li>
  )
}

function PlanState({ task, today }: { task: Task; today: IsoDate }) {
  if (task.unplacedMinutes > 0) {
    return <span className="is-late">{duration(task.unplacedMinutes)} için son güne kadar yer yok</span>
  }

  return task.nextStart
    ? <span>Sırada: {relativeDate(dateOf(task.nextStart), today)} {task.nextStart.slice(11)}</span>
    : <span>Ayrılan süre doldu. Bitti mi?</span>
}

function CompletedTask({ task }: { task: Task }) {
  const reopen = useChange(() => send('DELETE', `/tasks/${task.id}/completion`))

  return (
    <li>
      <span className="task"><b>{task.title}</b><span>{duration(task.minutes)}, son gün {longDate(task.deadline)}</span></span>
      <button type="button" className="button is-quiet" disabled={reopen.isPending} onClick={() => reopen.mutate()}>Geri al</button>
    </li>
  )
}
