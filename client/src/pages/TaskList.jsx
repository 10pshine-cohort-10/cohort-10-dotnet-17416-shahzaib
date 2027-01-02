import { useEffect } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/context'
import Alert from '../components/Alert'
import ImportExport from '../components/ImportExport'
import useLoad from '../hooks/useLoad'
import useTaskUpdates from '../hooks/useTaskUpdates'
import { options, PRIORITIES, STATUSES } from '../labels'

const PAGE_SIZE = 10

// The sv-SE locale formats a date as YYYY-MM-DD in local time, matching the API.
const isOverdue = (task) =>
  task.status !== 'Completed' && task.dueDate !== null && task.dueDate < new Date().toLocaleDateString('sv-SE')

export default function TaskList() {
  // Filters live in the URL, so they survive reloads and the back button.
  const [params, setParams] = useSearchParams()
  const { user } = useAuth()
  const page = Number(params.get('page')) || 1

  const query = new URLSearchParams(params)
  query.set('pageSize', PAGE_SIZE)
  const { data, error, loading, reload } = useLoad(`/tasks?${query}`)
  const categories = useLoad('/categories')
  useTaskUpdates(reload)

  const setFilter = (name, value) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(name, value)
        else next.delete(name)
        if (name !== 'page') next.delete('page')
        return next
      },
      { replace: true },
    )

  const pages = data ? Math.max(1, Math.ceil(data.total / PAGE_SIZE)) : 1
  const pastTheEnd = !loading && data !== null && page > pages
  // Deleting the last task on a page would otherwise leave an empty page behind.
  useEffect(() => {
    if (pastTheEnd) {
      setParams(
        (current) => {
          const next = new URLSearchParams(current)
          next.set('page', String(pages))
          return next
        },
        { replace: true },
      )
    }
  }, [pastTheEnd, pages, setParams])

  const filter = (name, label, children) => (
    <select aria-label={label} value={params.get(name) ?? ''} onChange={(e) => setFilter(name, e.target.value)}>
      <option value="">{label}: all</option>
      {children}
    </select>
  )

  return (
    <>
      <div className="toolbar">
        <h1>Tasks</h1>
        <Link to="/tasks/new" className="button">New task</Link>
      </div>
      <div className="filters">
        <input
          type="search"
          placeholder="Search tasks"
          value={params.get('search') ?? ''}
          onChange={(e) => setFilter('search', e.target.value)}
        />
        {filter('status', 'Status', options(STATUSES))}
        {filter('priority', 'Priority', options(PRIORITIES))}
        {filter(
          'categoryId',
          'Category',
          categories.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>),
        )}
        {filter('assignedToId', 'Assignee', <option value={user.id}>Me</option>)}
        {params.size > 0 && (
          <button type="button" className="secondary" onClick={() => setParams({}, { replace: true })}>
            Clear filters
          </button>
        )}
      </div>
      <ImportExport onImported={reload} />
      <Alert message={error} />

      {data?.items.length === 0 && <p>No tasks found.</p>}
      {data?.items.length > 0 && (
        <div className="table-wrap" aria-busy={loading}>
          <table>
            <thead>
              <tr>
                <th>Title</th>
                <th>Status</th>
                <th>Priority</th>
                <th>Due</th>
                <th>Category</th>
                <th>Assigned to</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((task) => (
                <tr key={task.id}>
                  <td><Link to={`/tasks/${task.id}`}>{task.title}</Link></td>
                  <td><span className={`badge ${task.status}`}>{STATUSES[task.status]}</span></td>
                  <td>{PRIORITIES[task.priority]}</td>
                  <td className={isOverdue(task) ? 'overdue' : undefined}>
                    {task.dueDate ?? '—'}
                    {isOverdue(task) && ' (overdue)'}
                  </td>
                  <td>{task.categoryName ?? '—'}</td>
                  <td>{task.assignedToName ?? 'Unassigned'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {data && (pages > 1 || page > 1) && (
        <div className="pager">
          <button type="button" disabled={page <= 1} onClick={() => setFilter('page', String(page - 1))}>Previous</button>
          <span>Page {page} of {pages}</span>
          <button type="button" disabled={page >= pages} onClick={() => setFilter('page', String(page + 1))}>Next</button>
        </div>
      )}
    </>
  )
}
