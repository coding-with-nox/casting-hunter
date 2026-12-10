import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router';
import { AppShell } from './components/shell/AppShell';

const AccessPage = lazy(() => import('./pages/AccessPage').then((m) => ({ default: m.AccessPage })));
const BandiArchivePage = lazy(() => import('./pages/bandi/BandiArchivePage').then((m) => ({ default: m.BandiArchivePage })));
const BandiRecurringCallsPage = lazy(() => import('./pages/bandi/BandiRecurringCallsPage').then((m) => ({ default: m.BandiRecurringCallsPage })));
const BandiContactsPage = lazy(() => import('./pages/bandi/BandiContactsPage').then((m) => ({ default: m.BandiContactsPage })));
const BandiInternationalPage = lazy(() => import('./pages/bandi/BandiInternationalPage').then((m) => ({ default: m.BandiInternationalPage })));
const BandiLayout = lazy(() => import('./pages/bandi/BandiLayout').then((m) => ({ default: m.BandiLayout })));
const BandiSettingsPage = lazy(() => import('./pages/bandi/BandiSettingsPage').then((m) => ({ default: m.BandiSettingsPage })));
const Dashboard = lazy(() => import('./pages/Dashboard').then((m) => ({ default: m.Dashboard })));
const CalendarPage = lazy(() => import('./pages/distribuzione/CalendarPage').then((m) => ({ default: m.CalendarPage })));
const MaterialsPage = lazy(() => import('./pages/distribuzione/MaterialsPage').then((m) => ({ default: m.MaterialsPage })));
const ReportPage = lazy(() => import('./pages/distribuzione/ReportPage').then((m) => ({ default: m.ReportPage })));
const ActivitiesPage = lazy(() => import('./pages/distribuzione/ActivitiesPage').then((m) => ({ default: m.ActivitiesPage })));
const DistribuzioneLayout = lazy(() => import('./pages/distribuzione/DistribuzioneLayout').then((m) => ({ default: m.DistribuzioneLayout })));
const OrganizationsPage = lazy(() => import('./pages/distribuzione/OrganizationsPage').then((m) => ({ default: m.OrganizationsPage })));
const PipelinePage = lazy(() => import('./pages/distribuzione/PipelinePage').then((m) => ({ default: m.PipelinePage })));
const Favorites = lazy(() => import('./pages/Favorites').then((m) => ({ default: m.Favorites })));
const NotFoundPage = lazy(() => import('./pages/NotFoundPage').then((m) => ({ default: m.NotFoundPage })));
const SearchTagsPage = lazy(() => import('./pages/SearchTagsPage').then((m) => ({ default: m.SearchTagsPage })));
const Settings = lazy(() => import('./pages/Settings').then((m) => ({ default: m.Settings })));
const SourcesPage = lazy(() => import('./pages/SourcesPage').then((m) => ({ default: m.SourcesPage })));

function App() {
  return (
    <Routes>
      <Route path="accesso" element={<Suspense fallback={null}><AccessPage /></Suspense>} />
      <Route element={<AppShell />}>
        <Route index element={<Navigate to="/casting" replace />} />
        <Route path="dashboard" element={<Navigate to="/casting" replace />} />
        <Route path="casting" element={<Dashboard />} />
        <Route path="casting/preferiti" element={<Favorites />} />
        <Route path="bandi" element={<BandiLayout />}>
          <Route index element={<BandiArchivePage />} />
          <Route path="internazionali" element={<BandiInternationalPage />} />
          <Route path="contatti" element={<BandiContactsPage />} />
          <Route path="call-ricorrenti" element={<BandiRecurringCallsPage />} />
          <Route path="impostazioni" element={<BandiSettingsPage />} />
        </Route>
        <Route path="tag" element={<SearchTagsPage />} />
        <Route path="distribuzione">
          <Route index element={<Navigate to="pipeline" replace />} />
          <Route element={<DistribuzioneLayout />}>
            <Route path="pipeline" element={<PipelinePage />} />
            <Route path="organizzazioni" element={<OrganizationsPage />} />
            <Route path="attivita" element={<ActivitiesPage />} />
            <Route path="calendario" element={<CalendarPage />} />
            <Route path="materiali" element={<MaterialsPage />} />
            <Route path="report" element={<ReportPage />} />
          </Route>
        </Route>
        <Route path="fonti" element={<SourcesPage />} />
        <Route path="impostazioni" element={<Settings />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}

export default App;
