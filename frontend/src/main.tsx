import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import '@fontsource-variable/inter'
import '@fontsource-variable/fraunces'
import './index.css'
import App from './App.tsx'
import { initAuth } from './auth/keycloak'
import { ProjectProvider } from './context/ProjectProvider'
import { ThemeProvider } from './context/ThemeProvider'
import { ToastProvider } from './components/ui/ToastProvider'

await initAuth();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <ThemeProvider>
        <ProjectProvider>
          <ToastProvider>
            <App />
          </ToastProvider>
        </ProjectProvider>
      </ThemeProvider>
    </BrowserRouter>
  </StrictMode>,
)
