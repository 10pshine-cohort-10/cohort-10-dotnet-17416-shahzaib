import { useAuth } from '../auth/context'
import Alert from '../components/Alert'
import useLoad from '../hooks/useLoad'

export default function Profile() {
  const { logout } = useAuth()
  const { data, error } = useLoad('/users/me')

  return (
    <div className="card">
      <h1>Profile</h1>
      <Alert message={error} />
      {data && (
        <dl>
          <div><dt>Name</dt><dd>{data.fullName}</dd></div>
          <div><dt>Email</dt><dd>{data.email}</dd></div>
          <div><dt>Role</dt><dd>{data.role}</dd></div>
          <div><dt>Member since</dt><dd>{new Date(data.createdAt).toLocaleDateString()}</dd></div>
        </dl>
      )}
      <button type="button" onClick={logout}>Log out</button>
    </div>
  )
}
