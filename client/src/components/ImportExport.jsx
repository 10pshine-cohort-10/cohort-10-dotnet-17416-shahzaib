import { useRef, useState } from 'react'
import { api } from '../api/client'
import Alert from './Alert'

export default function ImportExport({ onImported }) {
  const [notice, setNotice] = useState({ message: '', kind: 'error' })

  const fileInput = useRef(null)

  const exportTasks = async () => {
    try {
      const url = URL.createObjectURL(await api.download('/tasks/export'))
      const link = document.createElement('a')
      link.href = url
      link.download = 'tasks.json'
      link.click()
      URL.revokeObjectURL(url)
    } catch (e) {
      setNotice({ message: e.message, kind: 'error' })
    }
  }

  const importTasks = async (event) => {
    const input = event.target
    const file = input.files[0]
    if (!file) return
    try {
      const tasks = JSON.parse(await file.text())
      if (!Array.isArray(tasks)) throw new Error('The file must contain a list of tasks.')
      const { imported } = await api.post('/tasks/import', tasks)
      setNotice({ message: `Imported ${imported} task(s).`, kind: 'success' })
      onImported()
    } catch (e) {
      const message = e instanceof SyntaxError ? 'That file is not valid JSON.' : e.message
      setNotice({ message, kind: 'error' })
    } finally {
      input.value = ''
    }
  }

  return (
    <div className="import-export">
      <button type="button" className="secondary" onClick={exportTasks}>Export</button>
      <button type="button" className="secondary" onClick={() => fileInput.current.click()}>Import</button>
      <input ref={fileInput} type="file" accept=".json,application/json" onChange={importTasks} hidden />
      <Alert {...notice} />
    </div>
  )
}
