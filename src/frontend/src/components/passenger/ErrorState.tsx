import type { ReactNode } from 'react';
import { TriangleAlert } from 'lucide-react';

interface ErrorStateProps {
  title: string;
  message?: string;
  onRetry?: () => void;
  retryLabel?: string;
  action?: ReactNode;
}

export function ErrorState({ title, message, onRetry, retryLabel = 'Intentar de nuevo', action }: ErrorStateProps) {
  return (
    <div role="alert" className="rounded-card border border-danger-600/30 bg-danger-50 p-5 sm:p-6">
      <div className="flex items-start gap-3">
        <TriangleAlert aria-hidden="true" className="mt-0.5 shrink-0 text-danger-700" size={22} strokeWidth={1.75} />
        <div className="min-w-0">
          <p className="font-display text-lg font-bold text-neutral-900">{title}</p>
          {message ? <p className="mt-1 text-sm leading-6 text-neutral-700">{message}</p> : null}
          {onRetry || action ? (
            <div className="mt-4 flex flex-wrap items-center gap-3">
              {onRetry ? <button type="button" onClick={onRetry} className="h-11 rounded-button bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">{retryLabel}</button> : null}
              {action}
            </div>
          ) : null}
        </div>
      </div>
    </div>
  );
}
