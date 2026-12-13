import { Check } from 'lucide-react';
import type { ReactNode } from 'react';

const labels = ['Asientos', 'Pasajeros', 'Pago', 'Pasaje'];

/**
 * Barra fija bajo el encabezado con «Volver» y el stepper compacto (48 px de alto).
 * No ocupa espacio en el flujo (sin saltos de layout) y solo aparece (opacity/translate) cuando
 * el stepper grande salió de la pantalla; oculta queda con aria-hidden, inert e invisible.
 */
export function CheckoutTopBar({ step, back, visible = true }: { step: 1 | 2 | 3 | 4; back: ReactNode; visible?: boolean }) {
  const hiddenProps = visible ? {} : { inert: '' };
  return (
    <div
      data-testid="checkout-top-bar"
      aria-hidden={visible ? undefined : true}
      {...hiddenProps}
      className={`fixed inset-x-0 top-16 z-20 border-b border-neutral-200 bg-white motion-safe:transition-[opacity,transform,visibility] motion-safe:duration-base motion-safe:ease-brand-out ${visible ? 'visible translate-y-0 opacity-100' : 'invisible -translate-y-2 opacity-0'}`}
    >
      <div className="mx-auto flex h-12 max-w-container items-center gap-4 px-page-gutter">
        <div className="shrink-0">{back}</div>
        <nav aria-label="Pasos de compra" className="ml-auto min-w-0">
          <p className="text-sm font-semibold tabular-nums text-neutral-900 md:hidden">{step === 4 ? 'Compra completa' : <>Paso {step} de 4</>}</p>
          <ol className="hidden items-center gap-2 md:flex">
            {labels.map((label, index) => {
              const number = index + 1;
              const done = number < step || step === 4;
              const current = number === step && step !== 4;
              return (
                <li key={label} aria-current={current ? 'step' : undefined} className="flex items-center gap-2 text-sm">
                  {index > 0 ? <span aria-hidden="true" className={`h-0.5 w-6 rounded-full ${done || current ? 'bg-primary-600' : 'bg-neutral-200'}`} /> : null}
                  <span aria-hidden="true" className={`grid h-6 w-6 place-items-center rounded-full border-2 text-xs font-bold tabular-nums ${done ? 'border-primary-600 bg-primary-600 text-white' : current ? 'border-primary-700 bg-white text-primary-800' : 'border-neutral-200 bg-white text-neutral-500'}`}>{done ? <Check size={13} strokeWidth={3} /> : number}</span>
                  <span className={current ? 'font-semibold text-neutral-900' : done ? 'font-medium text-primary-800' : 'text-neutral-600'}>{label}</span>
                </li>
              );
            })}
          </ol>
        </nav>
      </div>
    </div>
  );
}
