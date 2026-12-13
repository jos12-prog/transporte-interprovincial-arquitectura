import { Check, Clock3 } from 'lucide-react';
import { seatTone } from '@/components/seats/seatStyles';

const swatch = 'relative grid h-9 w-9 shrink-0 place-items-center rounded-t-xl rounded-b-md border-2 text-xs font-bold tabular-nums';

/** Leyenda del plano: cada estado se distingue por forma o icono, no solo por color. */
export function SeatLegend() {
  return (
    <ul aria-label="Leyenda de asientos" className="grid w-full grid-cols-1 gap-x-6 gap-y-3 border-t border-neutral-200 pt-4 text-sm min-[420px]:grid-cols-2 xl:grid-cols-4">
      <li className="flex items-center gap-3">
        <span aria-hidden="true" className={`${swatch} ${seatTone.available}`}>12</span>
        <span><b className="block text-neutral-900">Libre</b><span className="text-xs text-neutral-600">Tócalo para elegirlo</span></span>
      </li>
      <li className="flex items-center gap-3">
        <span aria-hidden="true" className={`${swatch} ${seatTone.selected}`}>12<span className="absolute -right-1.5 -top-1.5 grid h-[18px] w-[18px] place-items-center rounded-full bg-accent-500 text-neutral-900 ring-2 ring-white"><Check size={11} strokeWidth={3} /></span></span>
        <span><b className="block text-neutral-900">Tu selección</b><span className="text-xs text-neutral-600">Asientos que estás comprando</span></span>
      </li>
      <li className="flex items-center gap-3">
        <span aria-hidden="true" className={`${swatch} ${seatTone.held}`}>12<span className="absolute -right-1.5 -top-1.5 grid h-[18px] w-[18px] place-items-center rounded-full border border-accent-600 bg-white text-accent-600 ring-2 ring-white"><Clock3 size={11} strokeWidth={2.5} /></span></span>
        <span><b className="block text-neutral-900">Retenido</b><span className="text-xs text-neutral-600">Otra persona lo está pagando</span></span>
      </li>
      <li className="flex items-center gap-3">
        <span aria-hidden="true" className={`${swatch} ${seatTone.occupied}`}>12</span>
        <span><b className="block text-neutral-900">Ocupado</b><span className="text-xs text-neutral-600">Ya pagado, no disponible</span></span>
      </li>
    </ul>
  );
}
