import { Check, Wifi } from 'lucide-react';
import type { ReactNode } from 'react';

const labels = ['Asientos', 'Pasajeros', 'Pago', 'Pasaje'];
const defaultHelps = ['Elige dónde viajar', 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF'];

export function CheckoutStepper({ step, summary, stageSummaries, heading, trailing }: { step: 1 | 2 | 3 | 4; summary?: string; stageSummaries?: string[]; heading?: string; trailing?: ReactNode }) {
  const subtitles = stageSummaries ?? defaultHelps.map((help, index) => index === step - 1 && summary ? summary : help);
  return <nav className="rounded-card border border-neutral-200 bg-white px-5 py-4 shadow-sm" aria-label="Pasos de compra">
    <div className="flex items-center justify-between gap-4 text-sm"><p>{heading ?? <>Paso {step} de 4 · <b>{step === 4 ? 'Descárgalo en PDF' : labels[step - 1]}</b></>}</p>{trailing ?? (step === 1 ? <span className="flex items-center gap-1.5 text-xs text-neutral-600"><Wifi aria-hidden="true" size={15} />Disponibilidad en tiempo real</span> : null)}</div>
    <ol className="mt-4 grid grid-cols-4 gap-2 text-center">
      {labels.map((label, index) => { const number = index + 1; const done = number < step || step === 4; const current = number === step && step !== 4; return <li key={label} aria-current={current ? 'step' : undefined} className={`relative flex flex-col items-center gap-1 text-xs before:absolute before:left-[calc(-50%+23px)] before:right-[calc(50%+23px)] before:top-[17px] before:h-1 before:rounded-full before:bg-neutral-200 before:content-[''] sm:text-sm ${index > 0 && (number - 1 < step || step === 4) ? 'before:bg-primary-600' : ''} ${index === 0 ? 'before:hidden' : ''}`}>
        <span className={`relative z-[1] grid h-9 w-9 place-items-center rounded-full border-2 font-bold ${done ? 'border-primary-600 bg-primary-600 text-white' : current ? 'border-accent-500 bg-accent-500 text-neutral-900 ring-4 ring-accent-100' : 'border-neutral-300 bg-white text-neutral-500'}`}>{done ? <Check size={17} /> : number}</span>
        <b>{label}</b><small className="hidden text-neutral-500 sm:block">{subtitles[index] ?? defaultHelps[index]}</small>
      </li>; })}
    </ol>
  </nav>;
}
