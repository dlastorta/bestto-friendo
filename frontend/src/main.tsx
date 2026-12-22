import React from 'react'
import ReactDOM from 'react-dom/client'
import App from './App'
import { redirectLegacySite } from './legacyRedirect'
import './styles.css'

if (!redirectLegacySite(window.location)) {
  ReactDOM.createRoot(document.getElementById('root')!).render(
    <React.StrictMode>
      <App />
    </React.StrictMode>,
  )
}
