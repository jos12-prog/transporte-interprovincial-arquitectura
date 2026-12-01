import { useEffect, useState } from 'react';
import { useOutletContext } from 'react-router-dom';
import { useAuth } from '@/auth/AuthContext';
import { getAgencyDashboard, type AgencyDashboard } from '@/api/agency-dashboard';
import { formatLimaDate, formatLimaTripDateTime } from '@/lib/format';

type Context = { agencyId: string; agencyName?: string; companyName?: string };
const money = (value: number) => `S/ ${value.toLocaleString('es-PE', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

export function AgencyDashboardPage() {
  const { agencyId, agencyName, companyName } = useOutletContext<Context>();
  const { session } = useAuth();
  const [data, setData] = useState<AgencyDashboard | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  useEffect(() => {
    let active = true;
    setLoading(true); setError('');
    if (!session || !agencyId) { setLoading(false); return; }
    getAgencyDashboard(session, agencyId).then(result => { if (active) setData(result); })
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudo cargar el panel.'); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [session, agencyId]);

  if (!agencyId) return <p role="status" className="rounded-xl border border-neutral-200 bg-white p-5 text-sm text-neutral-600">Selecciona una agencia activa.</p>;
  return <div className="space-y-6">
    <header><p className="text-[13px] text-neutral-500">{agencyName ?? 'Agencia'}</p><h1 className="mt-1 text-3xl font-semibold text-neutral-900">Panel de agencia</h1><p className="mt-2 text-sm text-neutral-600">Resumen de ventas y próximas salidas de {companyName ?? 'tu empresa'}.</p></header>
    {loading ? <div aria-label="Cargando panel" className="h-32 animate-pulse rounded-xl bg-neutral-100" role="status" /> : null}
    {error ? <p role="alert" className="rounded-xl border border-danger-200 bg-danger-50 p-4 text-sm text-danger-700">{error}</p> : null}
    {!loading && !error && data ? <>
      <section aria-label="Indicadores" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {[['Ventas de hoy', money(data.salesToday)], ['Ventas del mes', money(data.salesThisMonth)], ['Pasajes emitidos', String(data.ticketsIssuedToday)], ['Ocupación próxima', `${data.averageUpcomingOccupancy.toFixed(1)} %`]].map(([label, value]) => <article className="rounded-2xl border border-neutral-200 bg-white p-5 shadow-sm" key={label}><p className="text-sm text-neutral-500">{label}</p><p className="mt-2 text-2xl font-bold tabular-nums text-neutral-900">{value}</p>{label === 'Pasajes emitidos' ? <p className="mt-1 text-xs text-neutral-500">{data.salesByChannelToday.map(channel => `${channel.channel} ${money(channel.amount)}`).join(' · ') || 'Sin ventas'}</p> : null}</article>)}
      </section>
      <div className="grid gap-5 xl:grid-cols-[1.4fr_1fr]">
        <section className="rounded-2xl border border-neutral-200 bg-white p-5"><h2 className="font-semibold text-neutral-900">Próximas salidas</h2>{data.upcomingTrips.length ? <div className="mt-4 divide-y divide-neutral-100">{data.upcomingTrips.map(trip => <article className="flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0" key={trip.tripId}><div><p className="font-semibold">{trip.origin} – {trip.destination}</p><p className="text-xs text-neutral-500">{trip.vehicleName} · {trip.vehicleModelName} · {formatLimaTripDateTime(trip.departureAtUtc)}</p></div><span className="text-sm tabular-nums">{trip.confirmedSeats}/{trip.capacity} · {trip.occupancyPercent.toFixed(0)} %</span></article>)}</div> : <p className="mt-4 text-sm text-neutral-500">No hay salidas próximas.</p>}</section>
        <section className="rounded-2xl border border-neutral-200 bg-white p-5"><h2 className="font-semibold text-neutral-900">Ventas · últimos días</h2><svg aria-label="Ventas por día" className="mt-4 h-36 w-full" role="img" viewBox="0 0 280 120">{data.salesByDay.map((day, index) => { const max = Math.max(1, ...data.salesByDay.map(item => item.totalAmount)); const height = Math.max(2, (day.totalAmount / max) * 95); return <g key={day.localDate}><rect x={index * 19 + 5} y={105 - height} width="12" height={height} rx="3" className="fill-primary-600" /><title>{formatLimaDate(day.localDate)} · {money(day.totalAmount)}</title></g>; })}</svg><p className="text-xs text-neutral-500">Importes agrupados por fecha local.</p></section>
      </div>
      {data.alerts.length ? <section aria-label="Alertas de ocupación" className="rounded-2xl border border-warning-200 bg-warning-50 p-5"><h2 className="font-semibold text-warning-900">Alta ocupación · próximas 48 horas</h2><ul className="mt-3 space-y-2 text-sm text-warning-900">{data.alerts.map(alert => <li key={alert.tripId}>{alert.destination} · {formatLimaTripDateTime(alert.departureAtUtc)} · {alert.occupancyPercent.toFixed(0)} % ({alert.confirmedSeats}/{alert.capacity})</li>)}</ul></section> : null}
    </> : null}
  </div>;
}
