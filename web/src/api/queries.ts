import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { firstDay, lastDay, localTime, minutesInto, dateOf, type LocalTime, type Month } from '../calendar/dates.ts'
import { send } from './client.ts'
import type { CalendarData, EventDetails, Proposal, Session, Settings, Task } from './types.ts'

const SESSION = ['session']

/** Everything that belongs to the signed-in user. */
const MINE = ['mine']
const CALENDAR = [...MINE, 'calendar']
const PROPOSAL = [...MINE, 'proposal']

export const useSession = () =>
  useQuery({ queryKey: SESSION, queryFn: () => send<Session>('GET', '/session'), staleTime: Infinity })

/** A month together with its neighbours, so that the next page is already printed when it appears. */
export const useCalendar = (month: Month, enabled = true) =>
  useQuery({
    queryKey: [...CALENDAR, month],
    queryFn: () => send<CalendarData>('GET', `/calendar?from=${firstDay(month - 1)}&to=${lastDay(month + 2)}`),
    placeholderData: keepPreviousData,
    enabled,
  })

export const useProposal = (enabled = true) =>
  useQuery({
    queryKey: PROPOSAL,
    queryFn: async () => (await send<{ proposal: Proposal | null }>('GET', '/proposal')).proposal,
    enabled,
  })

export const useTasks = () => useQuery({ queryKey: [...MINE, 'tasks'], queryFn: () => send<Task[]>('GET', '/tasks') })

/** Read again whenever an event is opened. Not part of "mine", or a deleted event would be asked for once more. */
export const useEvent = (id: string) =>
  useQuery({ queryKey: ['event', id], queryFn: () => send<EventDetails>('GET', `/events/${id}`), gcTime: 0 })

export const useSettings = (enabled = true) =>
  useQuery({ queryKey: [...MINE, 'settings'], queryFn: () => send<Settings>('GET', '/settings'), enabled })

interface ChangeOptions<Output> {
  /** Called even if the component that made the change is gone by then. */
  onDone?(output: Output): void
  /** Whether the component shows errors itself. Otherwise they appear as a notice. */
  showsErrors?: boolean
}

/** A change to the calendar. DayWell may plan everything anew after any of them, so everything is read again. */
export function useChange<Input = void, Output = void>(
  change: (input: Input) => Promise<Output>, { onDone, showsErrors }: ChangeOptions<Output> = {},
) {
  const client = useQueryClient()

  return useMutation({
    mutationFn: change,
    onSuccess: (output) => onDone?.(output),
    onSettled: () => client.invalidateQueries({ queryKey: MINE }),
    meta: { showsErrors },
  })
}

/** Moves a block on the screen first and then on the server. If the server refuses, the block goes back. */
export function useMoveBlock({ onDone, showsErrors }: ChangeOptions<void> = {}) {
  const client = useQueryClient()

  return useMutation({
    mutationFn: ({ id, start }: { id: string; start: LocalTime }) => send('PUT', `/blocks/${id}`, { start }),
    onSuccess: () => onDone?.(),
    async onMutate({ id, start }) {
      await client.cancelQueries({ queryKey: MINE })

      client.setQueriesData<CalendarData>({ queryKey: CALENDAR }, (data) => data && {
        ...data,
        blocks: data.blocks.map((block) => {
          if (block.id !== id) {
            return block
          }

          const minutes = minutesInto(dateOf(block.start), block.end) - minutesInto(dateOf(block.start), block.start)
          return { ...block, start, end: localTime(dateOf(start), minutesInto(dateOf(start), start) + minutes), isPinned: true }
        }),
      })

      // The server drops a proposal as soon as the calendar changes.
      client.setQueryData(PROPOSAL, null)
    },
    onSettled: () => client.invalidateQueries({ queryKey: MINE }),
    meta: { showsErrors },
  })
}

/** Signing in or out. Nothing of the previous user may stay on the screen. */
export function useAccountChange<Input = void>(
  change: (input: Input) => Promise<void>, { onDone, showsErrors }: ChangeOptions<void> = {},
) {
  const client = useQueryClient()

  return useMutation({
    mutationFn: async (input: Input) => {
      await change(input)
      const session = await send<Session>('GET', '/session')
      client.removeQueries({ queryKey: MINE })
      client.setQueryData(SESSION, session)
    },
    onSuccess: () => onDone?.(),
    meta: { showsErrors },
  })
}

export function useRefreshSession() {
  const client = useQueryClient()
  return () => client.invalidateQueries({ queryKey: SESSION })
}
