import { Link } from 'react-router-dom'
import { useAuth } from '../auth/context'
import Alert from '../components/Alert'
import useLoad from '../hooks/useLoad'
import useTaskUpdates from '../hooks/useTaskUpdates'

const CARDS = [
  ['Pending', 'pending', 'Pending'],
  ['InProgress', 'inProgress', 'In progress'],
  ['Completed', 'completed', 'Completed'],
]

export default function Dashboard() {
  const { user, isAdmin } = useAuth()
  const { data, error, reload } = useLoad('/dashboard')
  useTaskUpdates(reload)

  return (
    <>
      <h1>Welcome, {user.fullName}</h1>
      <p>{isAdmin ? 'Showing tasks for all users.' : 'Showing tasks you created or are assigned to.'}</p>
      <Alert message={error} />
      <div className="stats">
        {CARDS.map(([status, key, label]) => (
          <Link key={key} to={`/tasks?status=${status}`} className={`card stat ${status}`}>
            <span>{data ? data[key] : '–'}</span>
            {label}
          </Link>
        ))}
      </div>
      {data && <p>Total: {data.total}</p>}
    </>
  )
}
