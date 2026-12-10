import { useMemo, useState } from 'react';
import { Database } from 'lucide-react';
import type { BandoSource } from '../../api/types';
import { CuratedSourceForm } from '../../components/bandi/CuratedSourceForm';
import { KeywordExclusions } from '../../components/bandi/KeywordExclusions';
import { ScrapeControls } from '../../components/bandi/ScrapeControls';
import { ScrapeResultSummary } from '../../components/bandi/ScrapeResultSummary';
import { SourceRow } from '../../components/bandi/SourceRegistryList';
import { Card, CardTitle } from '../../components/ui/Card';
import { ConfirmDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { Select } from '../../components/ui/Select';
import { LoadingRegion, Skeleton } from '../../components/ui/Skeleton';
import { useToast } from '../../components/ui/toast-context';
import { useBandi } from './bandi-context';

export function BandiSettingsPage() {
  const { data, scrape, sourcesApi: s, exclusionsApi, curatedSourcesCount } = useBandi();
  const { toast } = useToast();
  const [deleteTarget, setDeleteTarget] = useState<BandoSource | null>(null);

  const regioneOptions = useMemo(
    () => Array.from(new Set(data.sources.map(x => x.regione).filter(Boolean) as string[])).sort((a, b) => a.localeCompare(b)),
    [data.sources],
  );
  const filteredSources = s.regioneFilter === 'all' ? data.sources : data.sources.filter(x => x.regione === s.regioneFilter);

  if (!data.loaded) {
    return (
      <LoadingRegion label="Caricamento impostazioni bandi…" className="flex flex-col gap-5">
        <Skeleton height="7rem" /><Skeleton height="18rem" /><Skeleton height="9rem" />
      </LoadingRegion>
    );
  }

  return (
    <div className="flex flex-col gap-5">
      <Card as="section" padding="lg" aria-labelledby="bs-scrape">
        <CardTitle as="h2" id="bs-scrape" className="mb-4">Esegui scrape</CardTitle>
        <ScrapeControls scraping={scrape.scraping} scope={scrape.scrapeScope} curatedCount={curatedSourcesCount} onScrape={sc => { void scrape.handleScrape(sc); }} />
        {scrape.scrapeResult && <div className="mt-4"><ScrapeResultSummary result={scrape.scrapeResult} scope={scrape.scrapeScope} /></div>}
      </Card>

      <Card as="section" padding="lg" aria-labelledby="bs-registry">
        <CuratedSourceForm
          name={s.curatedName} baseUrl={s.curatedBaseUrl} international={s.curatedInternazionale} saving={s.savingCurated}
          onNameChange={s.setCuratedName} onBaseUrlChange={s.setCuratedBaseUrl} onInternationalChange={s.setCuratedInternazionale}
          onSubmit={() => { void s.handleCreateCuratedSource(); }}
        />
        <div className="mb-3 mt-5 flex flex-wrap items-center justify-between gap-3">
          <CardTitle as="h2" id="bs-registry">Registry fonti ({data.sources.length})</CardTitle>
          <Field label="Filtra per regione" hideLabel>
            <Select inputSize="sm" value={s.regioneFilter} onChange={e => s.setRegioneFilter(e.target.value)} wrapperClassName="min-w-48"
              options={[{ value: 'all', label: 'Tutte le regioni' }, ...regioneOptions.map(r => ({ value: r, label: r }))]} />
          </Field>
        </div>
        {filteredSources.length === 0 ? (
          <EmptyState
            variant="compact"
            icon={Database}
            title={data.sources.length === 0 ? 'Nessuna fonte disponibile' : 'Nessuna fonte per questa regione'}
          />
        ) : (
          <ul className="flex flex-col gap-2">
            {filteredSources.map(source => (
              <SourceRow
                key={source.name}
                source={source}
                editing={s.editingSource === source.name}
                editBaseUrl={s.editBaseUrl}
                editRegione={s.editRegione}
                saving={s.savingSource}
                onEdit={() => (s.editingSource === source.name ? s.setEditingSource(null) : s.handleEditSource(source))}
                onCancelEdit={() => s.setEditingSource(null)}
                onBaseUrlChange={s.setEditBaseUrl}
                onRegioneChange={s.setEditRegione}
                onSave={() => { void s.handleSaveSource(source.name); }}
                onToggle={enabled => { void s.handleToggleBandoSource(source.name, enabled); }}
                onDelete={() => setDeleteTarget(source)}
              />
            ))}
          </ul>
        )}
      </Card>

      <Card as="section" padding="lg" aria-labelledby="bs-excl">
        <CardTitle as="h2" id="bs-excl" className="mb-1">Parole chiave escluse</CardTitle>
        <p className="mb-4 text-body text-ink-muted">I bandi futuri che contengono queste parole nel titolo o nel testo vengono scartati durante lo scrape.</p>
        <KeywordExclusions
          exclusions={data.exclusions}
          word={exclusionsApi.newExclusionWord}
          saving={exclusionsApi.savingExclusion}
          onWordChange={exclusionsApi.setNewExclusionWord}
          onAdd={() => { void exclusionsApi.handleAddExclusion(); }}
          onDelete={w => { void exclusionsApi.handleDeleteExclusion(w); }}
        />
      </Card>

      <ConfirmDialog
        open={deleteTarget !== null}
        onOpenChange={o => { if (!o) setDeleteTarget(null); }}
        title={`Eliminare la fonte “${deleteTarget?.name ?? ''}”?`}
        description="La fonte non verrà più usata negli scrape. L'operazione non si può annullare."
        confirmLabel="Elimina fonte"
        tone="danger"
        onConfirm={async () => {
          await s.deleteSource(deleteTarget as BandoSource);
          toast({ tone: 'ok', title: 'Fonte eliminata' });
        }}
      />
    </div>
  );
}
