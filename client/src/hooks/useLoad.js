import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api/client'

/** GETs `path`, keeping the previous data visible while reloading. */
export default function useLoad(path) {
  const [state, setState] = useState({ path: null, data: null, error: '' })
  const latest = useRef(0)

  const reload = useCallback(() => {
    if (!path) return
    const request = ++latest.current
    api
      .get(path)
      .then((data) => request === latest.current && setState({ path, data, error: '' }))
      .catch((e) => request === latest.current && setState({ path, data: null, error: e.message }))
  }, [path])

  useEffect(reload, [reload])

  return { data: state.data, error: state.error, loading: state.path !== path, reload }
}
