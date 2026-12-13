import type { ReactNode } from 'react';
import { SearchX } from 'lucide-react';

export function EmptyState({ title, description, action, icon }: { title: string; description?: string; action?: ReactNode; icon?: ReactNode }) {
  return (
    <div className="rounded-card border border-neutral-200 bg-white px-6 py-12 text-center shadow-sm">
      <span aria-hidden="true" className="mx-auto grid h-14 w-14 place-items-center rounded-full bg-primary-50 text-primary-600">{icon ?? <SearchX size={28} strokeWidth={1.75} />}</span>
      <h2 className="mt-4 font-display text-xl font-bold text-neutral-900">{title}</h2>
      {description ? <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-neutral-600">{description}</p> : null}
      {action ? <div className="mt-6 flex flex-wrap items-center justify-center gap-3">{action}</div> : null}
    </div>
  );
}
