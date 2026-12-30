import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/context'

export default function Layout() {
  const { user, isAdmin } = useAuth()
  return (
    <>
      <header>
        <strong>Task Manager</strong>
        <nav>
          <NavLink to="/" end>Dashboard</NavLink>
          <NavLink to="/tasks">Tasks</NavLink>
          {isAdmin && <NavLink to="/admin">Admin</NavLink>}
          <NavLink to="/profile">{user.fullName}</NavLink>
        </nav>
      </header>
      <main>
        <Outlet />
      </main>
    </>
  )
}
