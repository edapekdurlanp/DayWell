import type { IsoDate, LocalTime } from '../calendar/dates.ts'

/** What the API sends and accepts. The full description is at /docs. */

export interface Session {
  user: User | null
  /** False on a server without a mail provider, where reminders cannot arrive. */
  sendsEmail: boolean
  /** Only in an app, which has a calendar of its own and works without an account as well. */
  app?: {
    /** How many changes have not reached the account yet. */
    unsent: number
    /** The account does not accept this device any more, so somebody has to sign in again. */
    isSignedOut: boolean
  }
}

export interface User {
  email: string | null
  isGuest: boolean
  isEmailConfirmed: boolean
  timeZone: string
}

export interface CalendarData {
  events: Occurrence[]
  blocks: Block[]
}

export interface Occurrence {
  eventId: string
  /** The date in the series, even if this occurrence was moved to another day. */
  date: IsoDate
  title: string
  start: LocalTime
  end: LocalTime
  repeats: boolean
  isChanged: boolean
}

export interface Block {
  id: string
  taskId: string
  title: string
  start: LocalTime
  end: LocalTime
  isPinned: boolean
  isTaskCompleted: boolean
}

export type Frequency = 'daily' | 'weekly' | 'monthly' | 'yearly'

export interface Repeat {
  frequency: Frequency
  interval: number
  /** 1 is Monday. */
  weekdays: number[] | null
  until: IsoDate | null
}

export interface OccurrenceDetails {
  title: string
  start: LocalTime
  end: LocalTime
}

export interface EventDetails extends OccurrenceDetails {
  repeat: Repeat | null
  reminderMinutes: number | null
}

export type Priority = 'low' | 'normal' | 'high'

export interface TaskDetails {
  title: string
  minutes: number
  deadline: IsoDate
  priority: Priority
}

export interface Task extends TaskDetails {
  id: string
  isCompleted: boolean
  /** Minutes for which there is no room before the deadline. */
  unplacedMinutes: number
  /** Null when all planned time has passed. */
  nextStart: LocalTime | null
}

export interface Settings {
  timeZone: string
  dayStart: string
  /** 00:00 means midnight. */
  dayEnd: string
  breakStart: string | null
  breakEnd: string | null
  /** 1 is Monday. */
  planDays: number[]
}

export interface Proposal {
  id: string
  status: 'open' | 'declined' | 'applied'
  moves: Move[]
  /** All blocks of the open tasks if the proposal is accepted. */
  blocks: ProposedBlock[]
}

export interface Move {
  taskId: string
  title: string
  minutes: number
  from: LocalTime | null
  to: LocalTime | null
}

export interface ProposedBlock {
  taskId: string
  title: string
  start: LocalTime
  end: LocalTime
  isPinned: boolean
}
