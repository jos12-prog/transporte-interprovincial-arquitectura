import { Clock3, TimerOff } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';

/** Segundos que faltan para la expiración entregada por la API; `null` si la fecha no es válida. */
export function holdSecondsLeft(expiresAtUtc: string, now: number): number | null {
  const expires = Date.parse(expiresAtUtc);
  if (Number.isNaN(expires)) return null;
  return Math.max(0, Math.ceil((expires - now) / 1000));
}

export function formatHoldRemaining(expiresAtUtc: string, now: number): string {
  const seconds = holdSecondsLeft(expiresAtUtc, now);
  if (seconds === null) return '--:--';
  return `${Math.floor(seconds / 60).toString().padStart(2, '0')}:${(seconds % 60).toString().padStart(2, '0')}`;
}

export function isHoldExpired(expiresAtUtc: string, now: number): boolean {
  return holdSecondsLeft(expiresAtUtc, now) === 0;
}

interface HoldCountdownProps {
  /** Expiración que ya entrega la API: este componente nunca la extiende ni la recalcula. */
  expiresAtUtc: string;
  label?: string;
  /** Reloj externo (ms). Si se omite, el componente solo repinta cada segundo. */
  now?: number;
  /** Acción para volver a elegir asiento cuando la retención expiró. */
  expiredAction?: ReactNode;
}

export function HoldCountdown({ expiresAtUtc, label = 'Tus asientos están reservados', now, expiredAction }: HoldCountdownProps) {
  const [tick, setTick] = useState(() => Date.now());
  useEffect(() => {
    if (now !== undefined) return undefined;
    const timer = window.setInterval(() => setTick(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, [now]);
  const current = now ?? tick;
  const seconds = holdSecondsLeft(expiresAtUtc, current);

  if (seconds === 0) {
    return (
      <div role="alert" className="flex items-start gap-3 rounded-card border border-danger-600/30 bg-danger-50 p-4">
        <TimerOff aria-hidden="true" className="mt-0.5 shrink-0 text-danger-700" size={22} strokeWidth={1.75} />
        <div className="min-w-0">
          <p className="font-display text-base font-bold text-neutral-900">La retención de tus asientos expiró</p>
          <p className="mt-1 text-sm leading-6 text-neutral-700">Los asientos volvieron a estar disponibles. Elige tus asientos otra vez para continuar con la compra.</p>
          {expiredAction ? <div className="mt-3">{expiredAction}</div> : null}
        </div>
      </div>
    );
  }

  const urgent = seconds !== null && seconds <= 60;
  return (
    <p role="timer" data-urgent={urgent ? 'true' : undefined} className={`inline-flex min-h-9 items-center gap-2 rounded-pill px-3.5 py-1 text-sm ${urgent ? 'bg-danger-50 text-danger-700' : 'bg-primary-50 text-primary-800'}`}>
      <Clock3 aria-hidden="true" size={16} className="shrink-0" />
      <span>{label}</span>{' '}
      <span className="font-display text-base font-bold tabular-nums">{formatHoldRemaining(expiresAtUtc, current)}</span>
    </p>
  );
}
