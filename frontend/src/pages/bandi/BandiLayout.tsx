import { useMemo } from 'react';
import { Outlet, useLocation } from 'react-router';
import { BandoDetailDrawer } from '../../components/bandi/BandoDetailDrawer';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Alert } from '../../components/ui/Alert';
import { TabNav } from '../../components/ui/Tabs';
import { useToast } from '../../components/ui/toast-context';
import { useExcludedParam } from '../../hooks/useExcludedParam';
import { useBandiData } from '../../hooks/useBandiData';
import { useBandiFilters } from '../../hooks/useBandiFilters';
import { useBandiScrape } from '../../hooks/useBandiScrape';
import { useBandoDetail } from '../../hooks/useBandoDetail';
import { useBandoSources } from '../../hooks/useBandoSources';
import { useKeywordExclusions } from '../../hooks/useKeywordExclusions';
import { useTeatroContacts } from '../../hooks/useTeatroContacts';
import { BANDI_TABS } from '../../lib/nav';
import type { BandiContextValue } from './bandi-context';

const TITLES: Record<string, { title: string; description?: string }> = {
  '/bandi': { title: 'Bandi', description: 'Archivio dei bandi raccolti dalle fonti.' },
  '/bandi/internazionali': { title: 'Bandi internazionali' },
  '/bandi/contatti': { title: 'Contatti teatri' },
  '/bandi/call-ricorrenti': { title: 'Call ricorrenti', description: 'Registro delle call che si ripetono. Le aperture sono stime: verifica sempre sul sito ufficiale.' },
  '/bandi/impostazioni': { title: 'Impostazioni bandi' },
};

/** Carica i dati dei bandi una sola volta e li condivide con le sotto-pagine. */
export function BandiLayout() {
  const { pathname } = useLocation();
  const { toast } = useToast();

  const [showExcluded, setShowExcluded] = useExcludedParam();
  const data = useBandiData(showExcluded);
  const filters = useBandiFilters(data.bandi);
  const scrape = useBandiScrape(data.load, data.setWarnings);
  const sourcesApi = useBandoSources(data.load, data.setWarnings);
  const contactsApi = useTeatroContacts(data.setContacts, data.setWarnings);
  const exclusionsApi = useKeywordExclusions(data.load, data.setExclusions, data.setWarnings);

  const internationalSourceNames = useMemo(
    () => new Set(data.sources.filter(s => s.regione === 'International').map(s => s.name)),
    [data.sources],
  );
  const internationalBandi = useMemo(
    () => data.bandi.filter(b => internationalSourceNames.has(b.sourceName)),
    [data.bandi, internationalSourceNames],
  );
  const curatedSourcesCount = useMemo(() => data.sources.filter(s => s.category.includes('P3')).length, [data.sources]);

  const normalized = pathname.replace(/\/+$/, '') || '/';
  const visibleList =
    normalized === '/bandi' ? filters.filteredBandi
    : normalized === '/bandi/internazionali' ? internationalBandi
    : null;

  const detail = useBandoDetail({
    bandi: data.bandi,
    setBandi: data.setBandi,
    setWarnings: data.setWarnings,
    visibleList,
    loading: !data.loaded,
    onError: message => toast({ tone: 'danger', title: 'Aggiornamento stato non riuscito', description: message }),
  });

  const ctx: BandiContextValue = {
    data, showExcluded, setShowExcluded, filters, detail, scrape, sourcesApi, contactsApi, exclusionsApi,
    internationalBandi, internationalSourceNames, curatedSourcesCount,
  };

  const header = TITLES[normalized] ?? TITLES['/bandi'];

  return (
    <PageContainer>
      <PageHeader title={header.title} description={header.description} />
      <div className="mb-5">
        <TabNav items={BANDI_TABS} aria-label="Sezioni Bandi" />
      </div>

      {data.warnings.length > 0 && (
        <Alert tone="warn" title="Attenzione" className="mb-5">
          <ul className="list-disc pl-4">
            {data.warnings.map((w, i) => <li key={`${i}-${w}`}>{w}</li>)}
          </ul>
        </Alert>
      )}

      <Outlet context={ctx} />

      <BandoDetailDrawer
        bando={visibleList ? detail.selectedBando : null}
        loading={detail.detailLoading}
        open={visibleList !== null && detail.selectedId !== null && detail.selectedBando !== null}
        onClose={detail.closeDetail}
        onSetUserStatus={(id, status) => { void detail.handleSetUserStatus(id, status); }}
      />
    </PageContainer>
  );
}
