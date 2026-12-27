import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/context'
import Layout from './components/Layout'
import Admin from './pages/Admin'
import AuthPage from './pages/AuthPage'
import Dashboard from './pages/Dashboard'
import NotFound from './pages/NotFound'
import Profile from './pages/Profile'
import TaskDetail from './pages/TaskDetail'
import TaskForm from './pages/TaskForm'
import TaskList from './pages/TaskList'

// These guards shape the UI only. The API enforces access on every request.
export default function App() {
  const { user, isAdmin } = useAuth()

  return (
    <Routes>
      <Route path="/login" element={<AuthPage key="login" mode="login" />} />
      <Route path="/signup" element={<AuthPage key="signup" mode="signup" />} />
      <Route element={user ? <Layout /> : <Navigate to="/login" replace />}>
        <Route path="/" element={<Dashboard />} />
        <Route path="/tasks" element={<TaskList />} />
        <Route path="/tasks/new" element={<TaskForm key="new" />} />
        <Route path="/tasks/:id" element={<TaskDetail />} />
        <Route path="/tasks/:id/edit" element={<TaskForm key="edit" />} />
        <Route path="/profile" element={<Profile />} />
        {isAdmin && <Route path="/admin" element={<Admin />} />}
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  )
}
