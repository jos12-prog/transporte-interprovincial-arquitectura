import { Check, Wifi } from 'lucide-react';
import type { ReactNode } from 'react';

const labels = ['Asientos', 'Pasajeros', 'Pago', 'Pasaje'];
const defaultHelps = ['Elige dónde viajar', 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF'];

export function CheckoutStepper({ step, summary, stageSummaries, heading, trailing }: { step: 1 | 2 | 3 | 4; summary?: string; stageSummaries?: string[]; heading?: string; trailing?: ReactNode }) {
  const subtitles = stageSummaries ?? defaultHelps.map((help, index) => index === step - 1 && summary ? summary : help);
  return <nav className="rounded-card border border-neutral-200 bg-white px-3 py-3 sm:px-5 sm:py-4" aria-label="Pasos de compra">
    <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 px-1 text-sm text-neutral-600"><p>{heading ?? <>Paso {step} de 4 · <b className="font-semibold text-neutral-900">{step === 4 ? 'Descárgalo en PDF' : labels[step - 1]}</b></>}</p>{trailing ?? (step === 1 ? <span className="flex items-center gap-1.5 text-xs text-neutral-600"><Wifi aria-hidden="true" size={15} />Disponibilidad en tiempo real</span> : null)}</div>
    <ol className="mt-4 grid grid-cols-4 gap-1 text-center sm:gap-2">
      {labels.map((label, index) => { const number = index + 1; const done = number < step || step === 4; const current = number === step && step !== 4; return <li key={label} aria-current={current ? 'step' : undefined} className={`relative flex flex-col items-center gap-1 text-xs before:absolute before:left-[calc(-50%+22px)] before:right-[calc(50%+22px)] before:top-[17px] before:h-[3px] before:rounded-full before:bg-neutral-200 before:content-[''] sm:text-sm ${index > 0 && (number - 1 < step || step === 4) ? 'before:bg-primary-600' : ''} ${index === 0 ? 'before:hidden' : ''}`}>
        <span className={`relative z-[1] grid h-9 w-9 place-items-center rounded-full border-2 font-bold tabular-nums ${done ? 'border-primary-600 bg-primary-600 text-white' : current ? 'border-primary-700 bg-white text-primary-800 ring-4 ring-primary-100' : 'border-neutral-200 bg-white text-neutral-500'}`}>{done ? <Check aria-hidden="true" size={17} strokeWidth={2.5} /> : number}</span>
        <b className={current ? 'font-semibold text-neutral-900' : done ? 'font-semibold text-primary-800' : 'font-medium text-neutral-600'}>{label}</b><small className="hidden max-w-full truncate text-neutral-600 sm:block">{subtitles[index] ?? defaultHelps[index]}</small>
      </li>; })}
    </ol>
  </nav>;
}
