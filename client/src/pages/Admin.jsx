import { useState } from 'react'
import { api } from '../api/client'
import { useAuth } from '../auth/context'
import Alert from '../components/Alert'
import useLoad from '../hooks/useLoad'

export default function Admin() {
  const { user } = useAuth()
  const users = useLoad('/users')
  const categories = useLoad('/categories')
  const [error, setError] = useState('')
  const [adding, setAdding] = useState(false)

  const run = async (action, after) => {
    setError('')
    try {
      await action()
      after()
    } catch (e) {
      setError(e.message)
    }
  }

  const addCategory = async (event) => {
    event.preventDefault()
    if (adding) return
    const form = event.target
    const name = form.elements.name.value
    setAdding(true)
    try {
      await run(
        () => api.post('/categories', { name }),
        () => {
          form.reset()
          categories.reload()
        },
      )
    } finally {
      setAdding(false)
    }
  }

  return (
    <>
      <h1>Administration</h1>
      <Alert message={error || users.error || categories.error} />
      <h2>Users</h2>
      <p>Changing a role signs that user out.</p>
      <div className="table-wrap">
        <table>
          <thead>
            <tr><th>Name</th><th>Email</th><th>Role</th></tr>
          </thead>
          <tbody>
            {users.data?.map((u) => (
              <tr key={u.id}>
                <td>{u.fullName}</td>
                <td>{u.email}</td>
                <td>
                  <select
                    aria-label={`Role of ${u.fullName}`}
                    value={u.role}
                    disabled={u.id === user.id}
                    onChange={(e) => run(() => api.put(`/users/${u.id}/role`, { role: e.target.value }), users.reload)}
                  >
                    <option>User</option>
                    <option>Admin</option>
                  </select>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h2>Categories</h2>
      <p>{categories.data?.map((c) => c.name).join(', ')}</p>
      <form className="filters" onSubmit={addCategory}>
        <input name="name" placeholder="New category" required maxLength={50} disabled={adding} />
        <button disabled={adding}>{adding ? 'Adding…' : 'Add'}</button>
      </form>
    </>
  )
}
