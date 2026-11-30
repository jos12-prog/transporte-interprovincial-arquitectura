import { Link } from 'react-router-dom';

const helpItems = [
  ['¿Cómo compro un pasaje?', 'Busca tu viaje, elige tus asientos y completa los datos de cada pasajero. Luego realiza el pago para confirmar la reserva.'],
  ['¿Qué ocurre si se rechaza mi pago?', 'Tus asientos pueden quedar retenidos durante 10 minutos. Si el pago no se confirma, la retención vence y los asientos vuelven a estar disponibles.'],
  ['¿Cuánto dura la retención?', 'Los asientos seleccionados se retienen por 10 minutos mientras completas el pago.'],
  ['¿Dónde descargo mi pasaje?', 'Cuando la compra se confirme, podrás descargar el PDF desde la pantalla de compra completa o desde Mis viajes.'],
];

export function PassengerHelpPage() {
  return <section className="mx-auto max-w-3xl px-page-gutter py-10 sm:py-14">
    <p className="text-sm font-semibold text-primary-700">Ayuda RutaAndina</p>
    <h1 className="mt-2 font-display text-3xl font-extrabold text-neutral-900">¿En qué podemos ayudarte?</h1>
    <p className="mt-2 text-neutral-600">Respuestas rápidas para comprar y consultar tus pasajes.</p>
    <div className="mt-8 divide-y divide-neutral-200 rounded-card border border-neutral-200 bg-white px-5 shadow-sm">
      {helpItems.map(([question, answer]) => <article key={question} className="py-5"><h2 className="font-semibold text-neutral-900">{question}</h2><p className="mt-2 text-sm leading-6 text-neutral-600">{answer}</p></article>)}
    </div>
    <Link to="/pasajero" className="mt-6 inline-flex rounded-button bg-primary-700 px-4 py-2.5 text-sm font-semibold text-white">Buscar viajes</Link>
  </section>;
}
