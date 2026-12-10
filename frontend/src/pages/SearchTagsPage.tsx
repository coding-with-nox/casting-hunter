import { Tags } from 'lucide-react';
import { useSearchParams } from 'react-router';
import type { TagMode, TagScope } from '../api/tagsApi';
import { PageContainer } from '../components/shell/PageContainer';
import { PageHeader } from '../components/shell/PageHeader';
import { TagGroupEditor } from '../components/tags/TagGroupEditor';
import { Alert } from '../components/ui/Alert';
import { EmptyState } from '../components/ui/EmptyState';
import { Tabs } from '../components/ui/Tabs';
import { useToast } from '../components/ui/toast-context';
import { useSearchTags } from '../hooks/useSearchTags';

const MODES: TagMode[] = ['Include', 'Require', 'Exclude'];

function scopeFromParam(v: string | null): TagScope {
  return v === 'bandi' ? 'Bandi' : 'Casting';
}

export function SearchTagsPage() {
  const [params, setParams] = useSearchParams();
  const scope = scopeFromParam(params.get('scheda'));
  const { toast } = useToast();

  const casting = useSearchTags('Casting');
  const bandi = useSearchTags('Bandi');
  const active = scope === 'Casting' ? casting : bandi;

  const onTabChange = (v: string) => {
    setParams(prev => { const next = new URLSearchParams(prev); next.set('scheda', v); return next; }, { replace: true });
  };

  const handleAdd = async (mode: TagMode, term: string) => { await active.add(mode, term); };

  const handleRemove = async (tag: { id: number; mode: TagMode; term: string }) => {
    const full = active.tags.find(t => t.id === tag.id);
    if (!full) return;
    try {
      await active.remove(full);
    } catch {
      toast({ tone: 'danger', title: 'Rimozione non riuscita', description: `Il tag «${tag.term}» è stato ripristinato.` });
      return;
    }
    toast({
      tone: 'info',
      title: `Tag «${tag.term}» rimosso`,
      action: {
        label: 'Annulla',
        onClick: () => {
          active.add(tag.mode, tag.term).catch(() => {
            toast({ tone: 'danger', title: 'Ripristino non riuscito', description: `Impossibile ricreare il tag «${tag.term}».` });
          });
        },
      },
    });
  };

  return (
    <PageContainer>
      <PageHeader title="Tag di ricerca" description="Decidono cosa mostrare in Casting e Bandi." />

      <Tabs
        value={scope === 'Casting' ? 'casting' : 'bandi'}
        onValueChange={onTabChange}
        aria-label="Scheda tag"
        items={[
          { value: 'casting', label: 'Casting', count: casting.loading ? undefined : casting.tags.length },
          { value: 'bandi', label: 'Bandi', count: bandi.loading ? undefined : bandi.tags.length },
        ]}
      />

      <div className="mt-4 flex flex-col gap-4">
        {active.error ? (
          <EmptyState
            icon={Tags}
            tone="error"
            title="Impossibile caricare i tag"
            description={active.error}
            primaryAction={{ label: 'Riprova', onClick: active.reload }}
          />
        ) : (
          <>
            {!active.loading && active.tags.length === 0 && (
              <EmptyState
                icon={Tags}
                variant="inline"
                title="Nessun filtro attivo"
                description="Senza tag vedi tutti gli annunci. Aggiungi parole per restringere o escludere."
              />
            )}
            <div className="grid gap-4 lg:grid-cols-3">
              {MODES.map(mode => (
                <TagGroupEditor
                  key={`${scope}-${mode}`}
                  mode={mode}
                  tags={active.tags.filter(t => t.mode === mode)}
                  isLoading={active.loading}
                  onAdd={term => handleAdd(mode, term)}
                  onRemove={handleRemove}
                />
              ))}
            </div>
            <Alert tone="info" title="Come funzionano">
              Maiuscole e accenti sono ignorati e la parola va trovata intera: «attore» non trova «attorerie».
              Per un prefisso aggiungi * alla fine: «attri*» trova attrice, attrici, attrito.
            </Alert>
          </>
        )}
      </div>
    </PageContainer>
  );
}
