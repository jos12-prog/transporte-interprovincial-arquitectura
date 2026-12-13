import { ChevronDown } from 'lucide-react';
import { Link } from 'react-router-dom';

const helpItems = [
  ['¿Cómo compro un pasaje?', 'Busca tu viaje, elige tus asientos y completa los datos de cada pasajero. Luego realiza el pago para confirmar la reserva.'],
  ['¿Qué ocurre si se rechaza mi pago?', 'Tus asientos pueden quedar retenidos durante 10 minutos. Si el pago no se confirma, la retención vence y los asientos vuelven a estar disponibles.'],
  ['¿Cuánto dura la retención?', 'Los asientos seleccionados se retienen por 10 minutos mientras completas el pago.'],
  ['¿Dónde descargo mi pasaje?', 'Cuando la compra se confirme, podrás descargar el PDF desde la pantalla de compra completa o desde Mis viajes.'],
];

const focusRing = 'focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';

export function PassengerHelpPage() {
  return <section className="mx-auto grid max-w-5xl gap-8 px-page-gutter py-10 sm:py-14 lg:grid-cols-[minmax(0,320px)_minmax(0,1fr)] lg:gap-14">
    <div>
      <h1 className="mt-2 font-display text-3xl font-extrabold tracking-tight text-neutral-900 sm:text-4xl">¿En qué podemos ayudarte?</h1>
      <p className="mt-3 text-neutral-600">Respuestas rápidas para comprar y consultar tus pasajes.</p>
      <Link to="/pasajero" className={`mt-6 inline-flex h-11 items-center rounded-button bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] ${focusRing}`}>Buscar viajes</Link>
    </div>
    <div className="divide-y divide-neutral-200 rounded-card border border-neutral-200 bg-white">
      {helpItems.map(([question, answer], index) => <details key={question} className="group px-5" open={index === 0}>
        <summary className={`flex min-h-14 cursor-pointer list-none items-center justify-between gap-4 rounded-button py-4 font-display text-base font-bold text-neutral-900 [&::-webkit-details-marker]:hidden ${focusRing}`}>{question}<ChevronDown aria-hidden="true" size={18} className="shrink-0 text-neutral-600 transition-transform duration-base ease-brand-out group-open:rotate-180" /></summary>
        <p className="pb-5 text-sm leading-6 text-neutral-600">{answer}</p>
      </details>)}
    </div>
  </section>;
}
