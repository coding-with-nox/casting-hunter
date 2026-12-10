import { useState, type ReactNode } from 'react';
import { crmApi } from '../../api/crmApi';
import type { Activity, ActivityRequest } from '../../api/crmTypes';
import { useToast } from '../ui/toast-context';
import { ConfirmDialog } from '../ui/Dialog';
import { ActivityFormDialog } from './ActivityFormDialog';
import { CompleteActivityDialog } from './CompleteActivityDialog';
import { RescheduleActivityDialog } from './RescheduleActivityDialog';

type Dialog =
  | { kind: 'complete'; activity: Activity; name: string }
  | { kind: 'reschedule'; activity: Activity; name: string }
  | { kind: 'cancel'; activity: Activity; name: string }
  | { kind: 'edit'; activity: Activity };

const toRequest = (a: Activity, patch: Partial<ActivityRequest> = {}): ActivityRequest => ({
  type: a.type, title: a.title, activityAt: a.activityAt, dueAt: a.dueAt, status: a.status, outcome: a.outcome, notes: a.notes, ...patch,
});

/** Azioni su una attività (completa, riprogramma, annulla, modifica) con i relativi dialog. */
export function useActivityActions(onChanged: (message: string) => void) {
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const { toast } = useToast();
  const close = () => setDialog(null);

  const nodes: ReactNode = (
    <>
      {dialog?.kind === 'complete' && (
        <CompleteActivityDialog
          title={dialog.name}
          onClose={close}
          onSubmit={async r => {
            const a = dialog.activity;
            await crmApi.updateActivity(a.opportunityId, a.id, toRequest(a, {
              status: 'Completata', activityAt: new Date().toISOString(), outcome: r.outcome ?? a.outcome,
            }));
            if (r.followUp) {
              await crmApi.createActivity(a.opportunityId, { type: 'FollowUp', title: r.followUp.title, status: 'DaFare', dueAt: r.followUp.dueAt });
            }
            close();
            onChanged('Attività completata');
            toast({
              tone: 'ok', title: 'Attività completata',
              action: {
                label: 'Annulla',
                onClick: () => {
                  void crmApi.updateActivity(a.opportunityId, a.id, toRequest(a, { status: 'DaFare' }))
                    .then(() => onChanged('Completamento annullato'))
                    .catch(e => toast({ tone: 'danger', title: 'Non riesco ad annullare', description: e instanceof Error ? e.message : undefined }));
                },
              },
            });
          }}
        />
      )}
      {dialog?.kind === 'reschedule' && (
        <RescheduleActivityDialog
          title={dialog.name}
          currentDue={dialog.activity.dueAt}
          onClose={close}
          onSubmit={async iso => {
            await crmApi.updateActivity(dialog.activity.opportunityId, dialog.activity.id, toRequest(dialog.activity, { dueAt: iso }));
            close();
            onChanged('Attività riprogrammata');
            toast({ tone: 'ok', title: 'Attività riprogrammata' });
          }}
        />
      )}
      {dialog?.kind === 'cancel' && (
        <ConfirmDialog
          nested open onOpenChange={o => { if (!o) close(); }}
          title="Annullare l'attività?" description={`«${dialog.name}» non comparirà più tra le cose da fare.`}
          confirmLabel="Annulla attività" cancelLabel="Mantieni" tone="danger"
          onConfirm={async () => {
            await crmApi.updateActivity(dialog.activity.opportunityId, dialog.activity.id, toRequest(dialog.activity, { status: 'Annullata' }));
            onChanged('Attività annullata');
          }}
        />
      )}
      {dialog?.kind === 'edit' && (
        <ActivityFormDialog
          activity={dialog.activity}
          onClose={close}
          onSaved={() => { close(); onChanged('Attività aggiornata'); toast({ tone: 'ok', title: 'Attività aggiornata' }); }}
        />
      )}
    </>
  );

  const accept = async (a: Activity) => {
    try {
      await crmApi.acceptActivity(a.opportunityId, a.id);
      onChanged('Suggerimento accettato');
      toast({ tone: 'ok', title: 'Suggerimento accettato' });
    } catch (e) { toast({ tone: 'danger', title: 'Non riesco ad accettare', description: e instanceof Error ? e.message : undefined }); }
  };
  const reject = async (a: Activity) => {
    try {
      await crmApi.updateActivity(a.opportunityId, a.id, toRequest(a, { status: 'Annullata' }));
      onChanged('Suggerimento rifiutato');
      toast({ tone: 'ok', title: 'Suggerimento rifiutato' });
    } catch (e) { toast({ tone: 'danger', title: 'Non riesco a rifiutare', description: e instanceof Error ? e.message : undefined }); }
  };

  return {
    accept,
    reject,
    complete: (activity: Activity, name = activity.title) => setDialog({ kind: 'complete', activity, name }),
    reschedule: (activity: Activity, name = activity.title) => setDialog({ kind: 'reschedule', activity, name }),
    cancel: (activity: Activity, name = activity.title) => setDialog({ kind: 'cancel', activity, name }),
    edit: (activity: Activity) => setDialog({ kind: 'edit', activity }),
    dialogs: nodes,
  };
}
