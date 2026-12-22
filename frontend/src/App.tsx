import { useEffect, useState } from 'react'

type ApiStatus = 'checking' | 'online' | 'offline'

export default function App() {
  const [status, setStatus] = useState<ApiStatus>('checking')

  useEffect(() => {
    fetch('/api/health')
      .then((response) => setStatus(response.ok ? 'online' : 'offline'))
      .catch(() => setStatus('offline'))
  }, [])

  return (
    <main>
      <h1>Veterinary Clinic</h1>
      <p>API status: {status}</p>
    </main>
  )
}
