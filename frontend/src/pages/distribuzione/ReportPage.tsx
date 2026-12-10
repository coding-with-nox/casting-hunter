import { useState } from 'react';
import { ChartColumn, Clock, Download, Landmark, Reply, Trophy, Wallet } from 'lucide-react';
import { crmApi } from '../../api/crmApi';
import type { ConversionReport, PipelineReport, TimesReport } from '../../api/crmTypes';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card, CardHeader, CardTitle } from '../../components/ui/Card';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { Input } from '../../components/ui/Input';
import { KpiCard } from '../../components/ui/KpiCard';
import { Select } from '../../components/ui/Select';
import { LoadingRegion, Skeleton } from '../../components/ui/Skeleton';
import { useToast } from '../../components/ui/toast-context';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';
import { useCrmQuery } from '../../hooks/useCrmQuery';
import { errorMessage } from '../../lib/crm-errors';
import { dateInputToIso, formatCurrency } from '../../lib/crm-format';

const pct = (v: number | null | undefined) => (v === null || v === undefined ? '—' : `${(v * 100).toLocaleString('it-IT', { maximumFractionDigits: 0 })}%`);
const days = (v: number | null | undefined) => (v === null || v === undefined ? '—' : `${v.toLocaleString('it-IT', { maximumFractionDigits: 1 })} g`);

/** Barra orizzontale CSS: il valore e' sempre scritto accanto (la barra non e' l'unica informazione). */
function Bar({ ratio, label }: { ratio: number; label: string }) {
  const w = Math.max(0, Math.min(1, ratio)) * 100;
  return (
    <div role="img" aria-label={label} className="h-2 w-full overflow-hidden rounded-full bg-sunken">
      <div className="h-full rounded-full bg-accent" style={{ width: `${w}%` }} />
    </div>
  );
}

interface Data { conversion: ConversionReport; times: TimesReport; pipeline: PipelineReport }

export function ReportPage() {
  const { meta, labelOf, campaigns, projectCampaignIds, version } = useCrm();
  const { project, projectId } = useProject();
  const { toast } = useToast();
  const [campaignId, setCampaignId] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [exporting, setExporting] = useState<string | null>(null);

  const visibleCampaigns = campaigns.filter(c => !projectCampaignIds || projectCampaignIds.includes(c.id));
  // Con un progetto scelto e una sola campagna, il filtro e' implicito.
  const effectiveCampaign = campaignId || (projectCampaignIds && projectCampaignIds.length === 1 ? projectCampaignIds[0] : '');
  const q = useCrmQuery<Data>(async () => {
    const f = { campaignId: effectiveCampaign || undefined, from: dateInputToIso(from) ?? undefined, to: dateInputToIso(to) ?? undefined };
    const [conversion, times, pipeline] = await Promise.all([
      crmApi.getConversionReport(f), crmApi.getTimesReport(f), crmApi.getPipelineReport(f.campaignId),
    ]);
    return { conversion, times, pipeline };
  }, `report:${effectiveCampaign}:${from}:${to}:${version}`);

  const exportCsv = async (kind: 'opportunities' | 'organizations' | 'contacts') => {
    setExporting(kind);
    try { await crmApi.downloadCsv(kind); toast({ tone: 'ok', title: 'CSV scaricato' }); }
    catch (e) { toast({ tone: 'danger', title: 'Esportazione non riuscita', description: errorMessage(e) }); }
    setExporting(null);
  };

  const d = q.data;
  const title = projectId === 'tutti' ? 'Report · Tutti i progetti' : `Report · ${project.name}`;
  const stageLabel = (k: string) => labelOf(meta.stages, k);
  const maxReached = Math.max(1, ...(d?.conversion.stages.map(s => s.reached) ?? [1]));
  const maxValue = Math.max(1, ...(d?.pipeline.stages.map(s => s.total) ?? [1]));
  const empty = d && d.conversion.stages.every(s => s.reached === 0) && d.pipeline.stages.every(s => s.count === 0);

  return (
    <PageContainer>
      <PageHeader
        title={title}
        description="Indicatori calcolati sui dati registrati nella pipeline."
        actions={
          <div className="flex flex-wrap gap-2">
            {(['opportunities', 'organizations', 'contacts'] as const).map(k => (
              <Button key={k} variant="secondary" size="sm" leadingIcon={Download} loading={exporting === k} onClick={() => { void exportCsv(k); }}>
                CSV {k === 'opportunities' ? 'trattative' : k === 'organizations' ? 'organizzazioni' : 'contatti'}
              </Button>
            ))}
          </div>
        }
      />

      <div className="mb-5 flex flex-wrap items-end gap-3">
        <Field label="Campagna">
          <Select value={campaignId} onChange={e => setCampaignId(e.target.value)}>
            <option value="">{projectCampaignIds ? 'Tutte le campagne del progetto' : 'Tutte le campagne'}</option>
            {visibleCampaigns.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </Select>
        </Field>
        <Field label="Create dal"><Input type="date" value={from} onChange={e => setFrom(e.target.value)} /></Field>
        <Field label="Create fino al"><Input type="date" value={to} onChange={e => setTo(e.target.value)} /></Field>
        {(campaignId || from || to) && <Button variant="ghost" size="sm" onClick={() => { setCampaignId(''); setFrom(''); setTo(''); }}>Reimposta filtri</Button>}
      </div>

      {q.error && !d ? (
        <Alert tone="danger" title="Non riesco a caricare i report" action={{ label: 'Riprova', onClick: q.reload }}>{q.error}</Alert>
      ) : q.loading && !d ? (
        <LoadingRegion label="Caricamento dei report…" className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {[0, 1, 2, 3].map(i => <Skeleton key={i} height="5.5rem" />)}
        </LoadingRegion>
      ) : !d || empty ? (
        <EmptyState variant="page" icon={ChartColumn} title="Ancora nessun dato da analizzare" description="I report si popolano man mano che registri trattative e cambi di fase." primaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }} />
      ) : (
        <div className="flex flex-col gap-6">
          <section aria-label="Indicatori principali" className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <KpiCard label="Valore pipeline aperta" icon={Wallet} value={formatCurrency(d.pipeline.openTotal)} helper={d.pipeline.openWithoutValue > 0 ? `${d.pipeline.openWithoutValue} senza valore` : 'Somma dei valori previsti'} tone={d.pipeline.openWithoutValue > 0 ? 'warn' : 'neutral'} />
            <KpiCard label="Valore pesato" icon={Landmark} value={formatCurrency(d.pipeline.openWeighted)} helper={d.pipeline.openWithoutProbability > 0 ? `${d.pipeline.openWithoutProbability} senza probabilità (contano 0)` : 'Valore × probabilità'} tone={d.pipeline.openWithoutProbability > 0 ? 'warn' : 'neutral'} />
            <KpiCard label="Tempo medio alla conferma" icon={Trophy} value={days(d.times.avgDaysToWin)} helper={d.times.winSamples > 0 ? `su ${d.times.winSamples} trattative` : 'Dati insufficienti'} />
            <KpiCard label="Tempo medio alla prima risposta" icon={Reply} value={days(d.times.avgDaysToFirstResponse)} helper={d.times.responseSamples > 0 ? `su ${d.times.responseSamples} trattative` : 'Dati insufficienti'} />
          </section>
          <p className="-mt-3 text-caption text-ink-muted">Valore confermato: {formatCurrency(d.pipeline.wonTotal) ?? '—'}</p>

          <Card as="section" aria-labelledby="rep-conv">
            <CardHeader><CardTitle id="rep-conv" as="h2">Conversione per fase</CardTitle></CardHeader>
            <ul className="flex flex-col gap-3">
              {d.conversion.stages.map(s => (
                <li key={s.stage} className="grid grid-cols-1 items-center gap-1 sm:grid-cols-[14rem_1fr_16rem] sm:gap-3">
                  <span className="text-body text-ink">{stageLabel(s.stage)}</span>
                  <Bar ratio={s.reached / maxReached} label={`${stageLabel(s.stage)}: ${s.reached} raggiunte`} />
                  <span className="text-caption tabular-nums text-ink-muted-strong">
                    {s.reached} raggiunte · {s.current} ora · da fase precedente {pct(s.conversionFromPrevious)}
                  </span>
                </li>
              ))}
            </ul>
          </Card>

          <Card as="section" aria-labelledby="rep-camp">
            <CardHeader><CardTitle id="rep-camp" as="h2">Conversione per campagna</CardTitle></CardHeader>
            {d.conversion.campaigns.length === 0 ? <p className="text-body text-ink-muted">Nessuna campagna con trattative.</p> : (
              <div className="overflow-x-auto">
                <table className="w-full text-body">
                  <caption className="sr-only">Esito delle trattative per campagna</caption>
                  <thead><tr className="border-b border-line text-left text-caption text-ink-muted-strong">
                    <th scope="col" className="py-2 pr-3">Campagna</th>
                    <th scope="col" className="px-3 text-right">Totale</th><th scope="col" className="px-3 text-right">Aperte</th>
                    <th scope="col" className="px-3 text-right">Confermate</th><th scope="col" className="px-3 text-right">Perse</th>
                    <th scope="col" className="pl-3 text-right">Tasso di successo</th>
                  </tr></thead>
                  <tbody className="tabular-nums">
                    {d.conversion.campaigns.map(c => (
                      <tr key={c.campaignId} className="border-b border-line last:border-0">
                        <th scope="row" className="py-2 pr-3 text-left font-medium text-ink">{c.campaignName}</th>
                        <td className="px-3 text-right">{c.total}</td><td className="px-3 text-right">{c.open}</td>
                        <td className="px-3 text-right">{c.won}</td><td className="px-3 text-right">{c.lost}</td>
                        <td className="pl-3 text-right">{pct(c.winRate)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            <Card as="section" aria-labelledby="rep-times">
              <CardHeader><CardTitle id="rep-times" as="h2">Tempi medi per fase</CardTitle></CardHeader>
              <dl>
                {d.times.stages.map(s => (
                  <div key={s.stage} className="flex items-baseline justify-between gap-3 border-b border-line py-1.5 last:border-0">
                    <dt className="flex items-center gap-1.5 text-body text-ink"><Clock aria-hidden="true" className="size-3.5 text-ink-muted" />{stageLabel(s.stage)}</dt>
                    <dd className="tabular-nums text-ink">{days(s.avgDays)} <span className="text-caption text-ink-muted">({s.samples})</span></dd>
                  </div>
                ))}
              </dl>
              <p className="mt-2 text-caption text-ink-muted">Tra parentesi il numero di osservazioni; «—» = dati insufficienti.</p>
            </Card>

            <Card as="section" aria-labelledby="rep-val">
              <CardHeader><CardTitle id="rep-val" as="h2">Valore per fase</CardTitle></CardHeader>
              <ul className="flex flex-col gap-3">
                {d.pipeline.stages.filter(s => s.count > 0).map(s => (
                  <li key={s.stage} className="flex flex-col gap-1">
                    <div className="flex items-baseline justify-between gap-3 text-body">
                      <span className="text-ink">{stageLabel(s.stage)} <span className="text-caption text-ink-muted">({s.count})</span></span>
                      <span className="tabular-nums text-ink">{formatCurrency(s.total)}</span>
                    </div>
                    <Bar ratio={s.total / maxValue} label={`${stageLabel(s.stage)}: ${formatCurrency(s.total)}`} />
                    <p className="text-caption text-ink-muted">Pesato {formatCurrency(s.weighted)}{s.missingValue > 0 ? ` · ${s.missingValue} senza valore` : ''}</p>
                  </li>
                ))}
              </ul>
            </Card>
          </div>
        </div>
      )}
    </PageContainer>
  );
}
