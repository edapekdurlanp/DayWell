import type { Saved } from './device.ts'

/** Keeps what an app knows on the device. */
export interface Storage {
  /** Changes whenever something is written, also by another window. */
  revision(): Promise<number>
  read(): Promise<Saved | undefined>
  /** Returns the new revision. */
  write(saved: Saved): Promise<number>
}

const STORE = 'device'

const done = <T>(request: IDBRequest<T>) =>
  new Promise<T>((resolve, reject) => {
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error)
  })

export async function openStorage(): Promise<Storage> {
  const opening = indexedDB.open('daywell', 1)
  opening.onupgradeneeded = () => opening.result.createObjectStore(STORE)
  const database = await done(opening)

  const get = <T>(key: string) => done<T | undefined>(database.transaction(STORE).objectStore(STORE).get(key))
  const revision = async () => (await get<number>('revision')) ?? 0

  return {
    revision,
    read: () => get<Saved>('saved'),
    async write(saved) {
      const next = (await revision()) + 1
      const transaction = database.transaction(STORE, 'readwrite')
      transaction.objectStore(STORE).put(saved, 'saved')
      transaction.objectStore(STORE).put(next, 'revision')

      await new Promise<void>((resolve, reject) => {
        transaction.oncomplete = () => resolve()
        transaction.onabort = () => reject(transaction.error)
      })

      return next
    },
  }
}
