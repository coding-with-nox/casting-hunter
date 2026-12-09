import { Check, X } from 'lucide-react';
import type { Bando } from '../../api/types';
import { cn } from '../../lib/cn';
import { Button } from '../ui/Button';

interface Props {
  userStatus: Bando['userStatus'];
  onChange: (status: 'Considerato' | 'Escluso' | null) => void;
}

export function BandoStatusActions({ userStatus, onChange }: Props) {
  return (
    <div className="grid grid-cols-2 gap-2">
      <Button
        aria-pressed={userStatus === 'Considerato'}
        leadingIcon={Check}
        className={cn(userStatus === 'Considerato' && 'border-ok bg-ok-soft text-ok hover:bg-ok-soft')}
        onClick={() => onChange(userStatus === 'Considerato' ? null : 'Considerato')}
      >
        Considera
      </Button>
      <Button
        aria-pressed={userStatus === 'Escluso'}
        leadingIcon={X}
        className={cn(userStatus === 'Escluso' && 'border-danger bg-danger-soft text-danger hover:bg-danger-soft')}
        onClick={() => onChange(userStatus === 'Escluso' ? null : 'Escluso')}
      >
        Escludi
      </Button>
    </div>
  );
}
