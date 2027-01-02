import { useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api } from '../api/client'
import Alert from '../components/Alert'
import useLoad from '../hooks/useLoad'
import useTaskUpdates from '../hooks/useTaskUpdates'
import { PRIORITIES, STATUSES } from '../labels'

export default function TaskDetail() {
  const { id } = useParams()
  const navigate = useNavigate()
  const { data: task, error, loading, reload } = useLoad(`/tasks/${id}`)
  const [deleteError, setDeleteError] = useState('')
  // Set while this page deletes the task, so the live update does not refetch it.
  const deleting = useRef(false)
  useTaskUpdates(({ taskId }) => {
    if (!deleting.current && (!taskId || taskId === Number(id))) reload()
  })

  const remove = async () => {
    if (!window.confirm(`Delete "${task.title}"? This cannot be undone.`)) return
    deleting.current = true
    try {
      await api.delete(`/tasks/${id}`)
      navigate('/tasks', { replace: true })
    } catch (e) {
      deleting.current = false
      setDeleteError(e.message)
    }
  }

  if (loading) return <p>Loading…</p>
  if (error) return <><Alert message={error} /><Link to="/tasks">Back to tasks</Link></>

  const rows = [
    ['Status', STATUSES[task.status]],
    ['Priority', PRIORITIES[task.priority]],
    ['Due date', task.dueDate ?? '—'],
    ['Category', task.categoryName ?? '—'],
    ['Assigned to', task.assignedToName ?? 'Unassigned'],
    ['Created by', task.createdByName],
    ['Last updated', new Date(task.updatedAt).toLocaleString()],
  ]

  return (
    <article className="card">
      <h1>{task.title}</h1>
      <p className="description">{task.description || 'No description.'}</p>
      <dl>
        {rows.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
      <Alert message={deleteError} />
      <div className="actions">
        <Link to={`/tasks/${id}/edit`} className="button">Edit</Link>
        {task.canDelete && <button type="button" className="danger" onClick={remove}>Delete</button>}
        <Link to="/tasks">Back to tasks</Link>
      </div>
    </article>
  )
}
