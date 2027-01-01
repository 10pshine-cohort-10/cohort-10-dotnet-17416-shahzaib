import { useEffect, useRef } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { getToken } from '../api/client'

/** Calls `onChange` whenever the server reports that a task the user can see has changed. */
export default function useTaskUpdates(onChange) {
  const handler = useRef(onChange)
  useEffect(() => {
    handler.current = onChange
  })

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/tasks', { accessTokenFactory: getToken })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.None)
      .build()

    connection.on('taskChanged', (message) => handler.current(message))
    // Changes may have been missed while disconnected.
    connection.onreconnected(() => handler.current({}))

    // Live updates are a bonus: the pages still work if the socket cannot connect.
    const started = connection.start().catch(() => {})
    return () => {
      started.then(() => connection.stop())
    }
  }, [])
}
