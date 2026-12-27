import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query'
import { isApp } from '../device/place.ts'
import { notify } from '../ui/notices.ts'
import { ApiError, messageOf } from './client.ts'
import type { Session } from './types.ts'

declare module '@tanstack/react-query' {
  interface Register {
    /** A form shows its errors itself, next to the button. */
    mutationMeta: { showsErrors?: boolean }
  }
}

const isSignedOut = (error: unknown) => error instanceof ApiError && error.code === 'signed_out'

/** Only what may go away by itself is tried again. */
const isTemporary = (error: unknown) => error instanceof ApiError && (error.status === 0 || error.status >= 500)

function forgetUser(error: unknown) {
  // An app keeps its calendar, whatever the server says.
  if (isSignedOut(error) && !isApp) {
    queryClient.setQueryData<Session>(['session'], (session) => session && { ...session, user: null })
  }
}

export const queryClient: QueryClient = new QueryClient({
  queryCache: new QueryCache({ onError: forgetUser }),
  mutationCache: new MutationCache({
    onError(error, _variables, _onMutateResult, mutation) {
      forgetUser(error)

      if (!mutation.meta?.showsErrors) {
        notify(messageOf(error))
      }
    },
  }),
  defaultOptions: {
    // Without a connection an app answers all the same, and the website has to say that it cannot.
    queries: {
      staleTime: 30_000, retry: (failures, error) => failures < 3 && isTemporary(error), networkMode: 'always', refetchOnReconnect: true,
    },
    mutations: { networkMode: 'always' },
  },
})
