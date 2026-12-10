import { useState } from 'react';
import { FolderOpen } from 'lucide-react';
import { MaterialsPanel } from '../../components/crm/MaterialsPanel';
import { PageContainer } from '../../components/shell/PageContainer';
import { PageHeader } from '../../components/shell/PageHeader';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { Select } from '../../components/ui/Select';
import { useCrm } from '../../context/crm-context';
import { useProject } from '../../context/project-context';

/** Materiali come link esterni (Drive, YouTube…), per produzione. Nessun upload. */
export function MaterialsPage() {
  const { campaigns, projectCampaignIds } = useCrm();
  const { project, projectId } = useProject();
  const [chosen, setChosen] = useState('');

  const productions = [...new Map(
    campaigns
      .filter(c => !projectCampaignIds || projectCampaignIds.includes(c.id))
      .map(c => [c.productionId, c.productionTitle ?? c.name] as const),
  ).entries()].map(([id, name]) => ({ id, name }));
  const current = productions.find(p => p.id === chosen)?.id ?? productions[0]?.id;
  const title = projectId === 'tutti' ? 'Materiali · Tutti i progetti' : `Materiali · ${project.name}`;

  return (
    <PageContainer>
      <PageHeader title={title} description="Link a dossier, trailer, foto e documenti. I file restano dove sono: qui si tiene solo il collegamento." />
      {productions.length === 0 || !current ? (
        <EmptyState variant="page" icon={FolderOpen} title="Nessuna produzione" description="I materiali si collegano a una produzione: configura prima una campagna." primaryAction={{ label: 'Vai alla pipeline', to: '/distribuzione/pipeline' }} />
      ) : (
        <div className="flex flex-col gap-4">
          {productions.length > 1 && (
            <Field label="Produzione" className="max-w-sm">
              <Select value={current} onChange={e => setChosen(e.target.value)} options={productions.map(p => ({ value: p.id, label: p.name }))} />
            </Field>
          )}
          <MaterialsPanel key={current} scope="productions" id={current} emptyHint="Aggiungi i link a dossier, trailer e foto: li ritroverai da qui quando prepari un invio." />
        </div>
      )}
    </PageContainer>
  );
}
