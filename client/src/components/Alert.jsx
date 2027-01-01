export default function Alert({ message, kind = 'error' }) {
  if (!message) return null
  return (
    <p className={`alert ${kind}`} role="alert">
      {message}
    </p>
  )
}
