import { ChevronUp, LoaderCircle } from 'lucide-react';
import { useId, useState, type ReactNode } from 'react';
import { formatLimaTime, type TripSearchResult } from '@/api/trips';
import { RouteLine } from '@/components/passenger/RouteLine';
import { formatLimaTripDateTime, formatTripDuration } from '@/lib/format';
import { formatVehicleName } from '@/lib/vehicleName';
import { cityCode } from '@/lib/passengerCatalog';

export interface SummaryLine {
  key: string;
  label: string;
  value?: string;
}

export interface SummaryAction {
  label: string;
  onClick?: () => void;
  /** `submit` + `form` permite accionar un formulario que vive fuera del resumen. */
  type?: 'button' | 'submit';
  form?: string;
  disabled?: boolean;
  busy?: boolean;
  busyLabel?: string;
  icon?: ReactNode;
}

interface BookingSummaryProps {
  trip?: TripSearchResult | null;
  /** Encabezado del panel; por defecto «Tu viaje». */
  title?: string;
  lines: SummaryLine[];
  emptyText?: string;
  /** Texto corto de la barra móvil, p. ej. «2 asientos seleccionados». */
  barTitle: string;
  total: string;
  action: SummaryAction;
  /** Texto de apoyo dentro del panel (retención, pago seguro…). */
  note?: ReactNode;
  /** Aviso que debe verse siempre, también con la barra móvil plegada. */
  notice?: ReactNode;
}

/**
 * Resumen de la compra: panel pegajoso en `lg` y barra inferior fija en móvil.
 * Es un solo bloque del DOM (una sola acción) que cambia de disposición con CSS;
 * en móvil el detalle se despliega con el botón de la barra.
 */
export function BookingSummary({ trip, title = 'Tu viaje', lines, emptyText = 'Aún no eliges asientos', barTitle, total, action, note, notice }: BookingSummaryProps) {
  const [open, setOpen] = useState(false);
  const detailId = useId();
  const vehicle = trip ? formatVehicleName(trip.vehicleDisplayName, trip.vehicleModelName) : '';
  const disabled = action.disabled || action.busy;

  return (
    <aside aria-label="Resumen de la compra" className="fixed inset-x-0 bottom-0 z-30 max-h-[80vh] overflow-y-auto border-t border-neutral-200 bg-white px-page-gutter pb-[max(.75rem,env(safe-area-inset-bottom))] pt-3 shadow-lg lg:sticky lg:inset-x-auto lg:bottom-auto lg:top-32 lg:z-auto lg:max-h-none lg:overflow-visible lg:rounded-card lg:border lg:p-5 lg:shadow-md">
      <div id={detailId} className={`${open ? 'block' : 'hidden'} pb-3 lg:block lg:pb-0`}>
        <h2 className="font-display text-lg font-bold text-neutral-900">{title}</h2>
        {trip ? (
          <div className="mt-3">
            <p className="font-display text-base font-bold text-neutral-900">{trip.origin} → {trip.destination}</p>
            <p className="mt-0.5 text-sm tabular-nums text-neutral-600">{formatLimaTripDateTime(trip.departureAtUtc)}</p>
            <div className="mt-3 grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3 gap-y-0.5">
              <p className="font-display text-xl font-extrabold leading-none tabular-nums text-neutral-900">{formatLimaTime(trip.departureAtUtc)}</p>
              <RouteLine label={formatTripDuration(trip.departureAtUtc, trip.arrivalAtUtc)} />
              <p className="font-display text-xl font-extrabold leading-none tabular-nums text-neutral-900">{formatLimaTime(trip.arrivalAtUtc)}</p>
              <p className="text-xs font-medium text-neutral-600">{cityCode(trip.origin)}</p>
              <span aria-hidden="true" />
              <p className="text-right text-xs font-medium text-neutral-600">{cityCode(trip.destination)}</p>
            </div>
            <p className="mt-3 text-sm text-neutral-600">{trip.companyName} · {trip.agencyName || trip.agencyCity}</p>
            {vehicle ? <p className="text-sm text-neutral-600">{vehicle}</p> : null}
          </div>
        ) : null}
        <ul aria-label="Detalle de asientos" className="mt-4 space-y-2.5 border-t border-dashed border-neutral-200 pt-4">
          {lines.length ? lines.map(line => (
            <li key={line.key} className="flex items-baseline justify-between gap-3 text-sm">
              <span className="min-w-0 truncate text-neutral-600">{line.label}</span>
              {line.value ? <span className="shrink-0 tabular-nums text-neutral-900">{line.value}</span> : null}
            </li>
          )) : <li className="text-sm text-neutral-600">{emptyText}</li>}
        </ul>
        {note ? <div className="mt-4 text-xs leading-5 text-neutral-600">{note}</div> : null}
      </div>

      <div className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 lg:mt-4 lg:block lg:border-t lg:border-neutral-200 lg:pt-4">
        <div className="min-w-0">
          <button type="button" aria-expanded={open} aria-controls={detailId} onClick={() => setOpen(value => !value)} className="-ml-1 flex min-h-11 max-w-full items-center gap-1 rounded-button px-1 text-left text-sm font-semibold text-neutral-900 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600 lg:hidden">
            <span className="truncate">{barTitle}</span>
            <ChevronUp aria-hidden="true" size={16} className={`shrink-0 text-neutral-600 transition-transform duration-base ease-brand-out ${open ? 'rotate-180' : ''}`} />
          </button>
          <p className="-mt-1 flex items-baseline justify-between gap-3 lg:mt-0">
            <span className="text-sm text-neutral-600">Total</span>
            <b className="font-display text-xl font-extrabold tabular-nums text-neutral-900 lg:text-2xl">{total}</b>
          </p>
        </div>
        <button
          type={action.type ?? 'button'}
          form={action.form}
          onClick={action.onClick}
          disabled={disabled}
          className="inline-flex h-12 min-w-[8.5rem] items-center justify-center gap-2 rounded-button bg-accent-500 px-5 text-base font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out enabled:hover-fine:bg-accent-600 enabled:active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-900 disabled:cursor-not-allowed disabled:bg-neutral-200 disabled:text-neutral-500 lg:mt-4 lg:w-full"
        >
          {action.busy ? <LoaderCircle aria-hidden="true" className="animate-spin" size={18} /> : action.icon}
          {action.busy ? action.busyLabel ?? 'Procesando…' : action.label}
        </button>
        {notice ? <div className="col-span-2 mt-2 text-xs text-neutral-700 lg:mt-3">{notice}</div> : null}
      </div>
    </aside>
  );
}
