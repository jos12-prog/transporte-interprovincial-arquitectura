import { Building2, QrCode, ShieldCheck, Timer } from 'lucide-react';

const ITEMS = [
  { icon: Timer, title: 'Asiento retenido 10 minutos', text: 'Mientras completas tus datos y pagas.' },
  { icon: ShieldCheck, title: 'Pago seguro con tarjeta', text: 'Procesado por Mercado Pago.' },
  { icon: QrCode, title: 'Pasaje digital con QR', text: 'Lo guardas en el celular y lo muestras al abordar.' },
  { icon: Building2, title: 'Empresas de Ayacucho', text: 'Viajas con transportistas de la región.' },
] as const;

export function TrustStrip() {
  return (
    <section aria-label="Por qué comprar en RutaAndina" className="border-b border-neutral-200 bg-white">
      <ul className="mx-auto grid max-w-container grid-cols-1 gap-x-8 gap-y-4 px-page-gutter py-5 sm:grid-cols-2 lg:grid-cols-4">
        {ITEMS.map(({ icon: Icon, title, text }) => (
          <li key={title} className="flex items-start gap-3">
            <Icon aria-hidden="true" className="mt-0.5 shrink-0 text-primary-600" size={22} strokeWidth={1.75} />
            <div>
              <p className="text-sm font-semibold text-neutral-900">{title}</p>
              <p className="text-sm text-neutral-600">{text}</p>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
