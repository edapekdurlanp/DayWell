import { send } from '../api/client.ts'
import { useChange } from '../api/queries.ts'
import type { Proposal } from '../api/types.ts'
import { duration, type IsoDate } from '../calendar/dates.ts'
import { describeMove } from './moves.ts'
import './proposal.css'

type Answer = 'apply' | 'decline' | 'undo'

interface Props {
  proposal: Proposal
  /** The day on which the card is shown. */
  date: IsoDate
  today: IsoDate
  /** Called before the plan is applied, so that the card can stay to offer the way back. */
  onApply(): void
}

const TEXTS: Record<Proposal['status'], string> = {
  open: 'Takvimin değişti. Bu işler için önerilen yeni yerler:',
  declined: 'Bu işler olduğu yerde kaldı. Önerilen yerler hâlâ geçerli:',
  applied: 'Plan güncellendi.',
}

/** DayWell never moves a planned task by itself. This is where it asks. */
export function ProposalCard({ proposal, date, today, onApply }: Props) {
  const answer = useChange((kind: Answer) => send('POST', `/proposal/${proposal.id}/${kind}`))


  function give(kind: Answer) {
    if (kind === 'apply') {
      onApply()
    }

    answer.mutate(kind)
  }

  const button = (kind: Answer, label: string, className: string) => (
    <button type="button" className={className} disabled={answer.isPending} onClick={() => give(kind)}>{label}</button>
  )

  return (
    <section className="proposal" aria-live="polite">
      <p>{TEXTS[proposal.status]}</p>
      <dl>
        {proposal.moves.map((move, i) => (
          <div key={i}>
            <dt>{move.title} ({duration(move.minutes)})</dt>
            <dd>{describeMove(move, date, today)}</dd>
          </div>
        ))}
      </dl>
      <div className="form-actions">
        {proposal.status === 'applied'
          ? button('undo', 'Geri al', 'button')
          : button('apply', 'Uygula', 'button is-mint')}
        {proposal.status === 'open' && button('decline', 'Böyle kalsın', 'button')}
      </div>
    </section>
  )
}
