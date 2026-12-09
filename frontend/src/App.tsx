import { Navigate, Route, Routes } from 'react-router';
import { AppShell } from './components/shell/AppShell';
import { BandiArchivePage } from './pages/bandi/BandiArchivePage';
import { BandiContactsPage } from './pages/bandi/BandiContactsPage';
import { BandiInternationalPage } from './pages/bandi/BandiInternationalPage';
import { BandiLayout } from './pages/bandi/BandiLayout';
import { BandiSettingsPage } from './pages/bandi/BandiSettingsPage';
import { Dashboard } from './pages/Dashboard';
import { CalendarPage } from './pages/distribuzione/DistribuzionePages';
import { ActivitiesPage } from './pages/distribuzione/ActivitiesPage';
import { DistribuzioneLayout } from './pages/distribuzione/DistribuzioneLayout';
import { OrganizationsPage } from './pages/distribuzione/OrganizationsPage';
import { PipelinePage } from './pages/distribuzione/PipelinePage';
import { Favorites } from './pages/Favorites';
import { NotFoundPage } from './pages/NotFoundPage';
import { Settings } from './pages/Settings';
import { SourcesPage } from './pages/SourcesPage';

function App() {
  return (
    <Routes>
      <Route element={<AppShell />}>
        <Route index element={<Navigate to="/casting" replace />} />
        <Route path="dashboard" element={<Navigate to="/casting" replace />} />
        <Route path="casting" element={<Dashboard />} />
        <Route path="casting/preferiti" element={<Favorites />} />
        <Route path="bandi" element={<BandiLayout />}>
          <Route index element={<BandiArchivePage />} />
          <Route path="internazionali" element={<BandiInternationalPage />} />
          <Route path="contatti" element={<BandiContactsPage />} />
          <Route path="impostazioni" element={<BandiSettingsPage />} />
        </Route>
        <Route path="distribuzione">
          <Route index element={<Navigate to="pipeline" replace />} />
          <Route element={<DistribuzioneLayout />}>
            <Route path="pipeline" element={<PipelinePage />} />
            <Route path="organizzazioni" element={<OrganizationsPage />} />
            <Route path="attivita" element={<ActivitiesPage />} />
          </Route>
          <Route path="calendario" element={<CalendarPage />} />
        </Route>
        <Route path="fonti" element={<SourcesPage />} />
        <Route path="impostazioni" element={<Settings />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}

export default App;
