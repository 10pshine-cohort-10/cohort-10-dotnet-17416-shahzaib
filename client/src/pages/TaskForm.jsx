import { useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { api } from '../api/client'
import { useAuth } from '../auth/context'
import Alert from '../components/Alert'
import useLoad from '../hooks/useLoad'
import { options, PRIORITIES, STATUSES } from '../labels'

const EMPTY = { title: '', description: '', status: 'Pending', priority: 'Medium' }

/** Creates a task, or edits one when the route has an id. */
export default function TaskForm() {
  const { id } = useParams()
  const { user } = useAuth()
  const navigate = useNavigate()
  const existing = useLoad(id ? `/tasks/${id}` : null)
  const users = useLoad('/users/assignable')
  const categories = useLoad('/categories')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  // A result kept from another task must not fill this form.
  if (id && existing.loading) return <p>Loading…</p>
  const loadError = existing.error || users.error || categories.error
  if (loadError) return <Alert message={loadError} />
  // The inputs are uncontrolled, so render only once their initial values are known.
  if ((id && !existing.data) || !users.data || !categories.data) return <p>Loading…</p>

  const task = id ? existing.data : { ...EMPTY, assignedToId: user.id }
  const canReassign = !id || task.canReassign
  // Without its own option a stored value missing from the list would be saved as empty.
  const missing = (list, value) => value && !list.some((item) => item.id === value)

  const submit = async (event) => {
    event.preventDefault()
    const fields = Object.fromEntries(new FormData(event.target))
    const body = {
      ...fields,
      dueDate: fields.dueDate || null,
      categoryId: fields.categoryId ? Number(fields.categoryId) : null,
      // A disabled select is not submitted, so keep the current assignee.
      assignedToId: canReassign ? Number(fields.assignedToId) || null : task.assignedToId,
    }
    setError('')
    setBusy(true)
    try {
      const saved = id ? await api.put(`/tasks/${id}`, body) : await api.post('/tasks', body)
      navigate(`/tasks/${saved.id}`, { replace: true })
    } catch (e) {
      setError(e.message)
      setBusy(false)
    }
  }

  return (
    <form className="card" onSubmit={submit}>
      <h1>{id ? 'Edit task' : 'New task'}</h1>
      <Alert message={error} />
      <label>
        Title
        <input name="title" defaultValue={task.title} required maxLength={200} />
      </label>
      <label>
        Description
        <textarea name="description" defaultValue={task.description ?? ''} maxLength={2000} rows={4} />
      </label>
      <div className="grid">
        <label>
          Status
          <select name="status" defaultValue={task.status}>{options(STATUSES)}</select>
        </label>
        <label>
          Priority
          <select name="priority" defaultValue={task.priority}>{options(PRIORITIES)}</select>
        </label>
        <label>
          Due date
          <input name="dueDate" type="date" defaultValue={task.dueDate ?? ''} />
        </label>
        <label>
          Category
          <select name="categoryId" defaultValue={task.categoryId ?? ''}>
            <option value="">None</option>
            {missing(categories.data, task.categoryId) && (
              <option value={task.categoryId}>{task.categoryName}</option>
            )}
            {categories.data.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
        <label>
          Assigned to
          <select name="assignedToId" defaultValue={task.assignedToId ?? ''} disabled={!canReassign}>
            <option value="">Unassigned</option>
            {id && missing(users.data, task.assignedToId) && (
              <option value={task.assignedToId}>{task.assignedToName}</option>
            )}
            {users.data.map((u) => <option key={u.id} value={u.id}>{u.fullName}</option>)}
          </select>
        </label>
      </div>
      <div className="actions">
        <button disabled={busy}>{id ? 'Save changes' : 'Create task'}</button>
        <button type="button" className="secondary" onClick={() => navigate(-1)}>Cancel</button>
      </div>
    </form>
  )
}
