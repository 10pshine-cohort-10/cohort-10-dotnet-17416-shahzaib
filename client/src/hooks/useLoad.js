import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api/client'

/** GETs `path`, keeping the previous data visible while reloading. */
export default function useLoad(path) {
  const [state, setState] = useState({ path: null, data: null, error: '' })
  const latest = useRef(0)
  const currentPath = useRef(path)

  // Reads the path when called, so a callback kept from an earlier render reloads what is shown now.
  const reload = useCallback(() => {
    const path = currentPath.current
    if (!path) return
    const request = ++latest.current
    api
      .get(path)
      .then((data) => request === latest.current && setState({ path, data, error: '' }))
      .catch((e) => request === latest.current && setState({ path, data: null, error: e.message }))
  }, [])

  useEffect(() => {
    currentPath.current = path
    reload()
  }, [path, reload])

  return { data: state.data, error: state.error, loading: state.path !== path, reload }
}
