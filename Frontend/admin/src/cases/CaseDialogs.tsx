import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { cases } from '../api/endpoints'
import type { Schemas } from '../api/types'
import { SelectField, TextField } from '../components/Field'
import { today } from '../components/format'
import { SensitiveDialog } from '../components/SensitiveDialog'
import styles from '../components/Screens.module.css'

/** Ask the customer, the provider or both for more information (the case waits for their answer). */
export function RequestInfoDialog({ open, onClose, onSend, caseNumber }: {
  open: boolean; onClose: () => void; caseNumber: string
  onSend: (body: Schemas['CaseInfoRequest'], key: string) => Promise<unknown>
}) {
  const [to, setTo] = useState('Customer')
  const [due, setDue] = useState('')
  return (
    <SensitiveDialog open={open} title="Ask for information" actionLabel="Send question" textLabel="Question" textHint="The person you ask sees this message."
      consequence={<>The case <strong>{caseNumber}</strong> waits for their answer. Asking counts as the first response.</>}
      onClose={() => { setTo('Customer'); setDue(''); onClose() }}
      onConfirm={(reason, key) => onSend({ to, message: reason.text, dueDate: due || null }, key)}>
      <div className={styles.outcomeFields} style={{ marginBottom: 12 }}>
        <SelectField label="Ask" value={to} onChange={(e) => setTo(e.target.value)}>
          <option value="Customer">The customer</option>
          <option value="Provider">The provider</option>
          <option value="Both">Both</option>
        </SelectField>
        <TextField label="Answer by" optional type="date" min={today()} value={due} onChange={(e) => setDue(e.target.value)} hint="By 6 PM that day; tomorrow if left empty." />
      </div>
    </SensitiveDialog>
  )
}

/** Give a case (or several) to a support agent; shows each agent's open cases to spread the work. */
export function AssignDialog({ open, onClose, onAssign, label, current }: {
  open: boolean; onClose: () => void; label: string; current?: string | null
  onAssign: (agentId: string, note: string | null, key: string) => Promise<unknown>
}) {
  const agents = useQuery({ queryKey: ['case-agents'], queryFn: cases.agents, enabled: open, staleTime: 60_000 })
  const [agent, setAgent] = useState('')
  const items = (agents.data?.items ?? []).filter((a) => a.userPublicId !== current)
  return (
    <SensitiveDialog open={open} title="Assign to an agent" actionLabel="Assign" reasonRequired={false} minText={0} textLabel="Note for the agent"
      consequence={<>Give <strong>{label}</strong> to a support agent. It appears in their case list.</>}
      canConfirm={!!agent}
      onClose={() => { setAgent(''); onClose() }}
      onConfirm={(reason, key) => onAssign(agent, reason.text || null, key)}>
      <SelectField label="Agent" value={agent} onChange={(e) => setAgent(e.target.value)}
        hint={agents.isLoading ? 'Loading agents…' : items.length === 0 ? 'No other active support agents.' : undefined}>
        <option value="">Choose an agent</option>
        {items.map((a) => <option key={a.userPublicId} value={a.userPublicId}>{a.name} — {a.openCases} open</option>)}
      </SelectField>
    </SensitiveDialog>
  )
}
