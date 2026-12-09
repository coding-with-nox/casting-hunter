import type { ReactNode } from 'react';
import { Check, Hourglass, type LucideIcon } from 'lucide-react';
import { useProject } from '../context/project-context';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { Badge } from '../components/ui/Badge';
import { Card } from '../components/ui/Card';
import { EmptyState } from '../components/ui/EmptyState';

interface PlaceholderPageProps {
  title: string;
  icon: LucideIcon;
  emptyTitle: string;
  /** Riceve il nome del progetto tra virgolette ("Le mani") o "tutti i progetti". */
  description: (project: string) => string;
  features: string[];
  primaryAction: { label: string; to: string };
  secondaryAction?: { label: string; to: string };
  /** Le pagine Distribuzione dipendono dal progetto selezionato. */
  projectScoped?: boolean;
  extra?: ReactNode;
}

export function PlaceholderPage({
  title, icon, emptyTitle, description, features, primaryAction, secondaryAction, projectScoped = true, extra,
}: PlaceholderPageProps) {
  const { project, projectId } = useProject();
  const label = projectId === 'tutti' ? 'tutti i progetti' : `“${project.name}”`;
  const pageTitle = projectScoped ? `${title} · ${project.name}` : title;

  return (
    <PageContainer>
      <PageHeader
        title={pageTitle}
        documentTitle={pageTitle}
        meta={<Badge tone="gold" icon={Hourglass}>In arrivo</Badge>}
      />
      <Card tone="dashed" padding="lg">
        <EmptyState
          icon={icon}
          variant="page"
          title={emptyTitle}
          description={description(label)}
          primaryAction={primaryAction}
          secondaryAction={secondaryAction}
        >
          {features.length > 0 && (
            <ul className="mt-4 flex max-w-md flex-col gap-1.5 text-left text-body text-ink-muted-strong">
              {features.map(f => (
                <li key={f} className="flex items-start gap-2">
                  <Check aria-hidden="true" className="mt-0.5 size-4 shrink-0 text-ok" />
                  {f}
                </li>
              ))}
            </ul>
          )}
        </EmptyState>
      </Card>
      {extra}
    </PageContainer>
  );
}
