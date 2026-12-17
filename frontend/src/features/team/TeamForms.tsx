import { useState } from 'react'
import type { Invitation } from '../admin/api'
import { apiMessage, isEmail } from '../admin/format'
import { Field, fieldClass, Modal } from '../admin/ui'
import { useInviteAnalyst, useRenameMember } from '../workspace/team-api'
import type { TeamMember } from '../workspace/team-api'

/** Invites an Analyst; the API sets the role and organisation. */
export function InviteAnalystForm({
  onClose,
  onInvited,
}: {
  onClose: () => void
  onInvited: (invitation: Invitation) => void
}) {
  const invite = useInviteAnalyst()
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    const problem =
      (name.trim().length < 2 ? 'Enter the full name.' : null) ??
      (!isEmail(email.trim()) ? 'Enter a valid e-mail address.' : null)
    if (problem) return setError(problem)

    invite.mutate(
      { name: name.trim(), email: email.trim().toLowerCase() },
      {
        onSuccess: (invitation) => {
          onClose()
          onInvited(invitation)
        },
        onError: (e) => setError(apiMessage(e)),
      },
    )
  }

  return (
    <Modal
      title="Add user"
      description="They join as an Analyst and receive an invitation e-mail with a one-time temporary password."
      onClose={onClose}
      onSubmit={submit}
      submitLabel={invite.isPending ? 'Inviting…' : 'Send invitation'}
      error={error}
    >
      <Field label="Full name">
        <input
          className={fieldClass}
          value={name}
          maxLength={100}
          autoFocus
          onChange={(e) => setName(e.target.value)}
        />
      </Field>
      <Field
        label="Work e-mail"
        hint="Used to sign in. Your organisation's Analyst seat allowance is checked."
      >
        <input
          type="email"
          className={fieldClass}
          value={email}
          maxLength={254}
          onChange={(e) => setEmail(e.target.value)}
        />
      </Field>
    </Modal>
  )
}

export function RenameForm({ member, onClose }: { member: TeamMember; onClose: () => void }) {
  const rename = useRenameMember()
  const [name, setName] = useState(member.name)
  const [error, setError] = useState<string | null>(null)

  const submit = () => {
    if (name.trim().length < 2) return setError('Enter the full name.')
    rename.mutate(
      { id: member.id, name: name.trim() },
      { onSuccess: onClose, onError: (e) => setError(apiMessage(e)) },
    )
  }

  return (
    <Modal
      title="Rename Analyst"
      description={member.email}
      onClose={onClose}
      onSubmit={submit}
      submitLabel={rename.isPending ? 'Saving…' : 'Save'}
      error={error}
    >
      <Field label="Full name">
        <input
          className={fieldClass}
          value={name}
          maxLength={100}
          autoFocus
          onChange={(e) => setName(e.target.value)}
        />
      </Field>
    </Modal>
  )
}
