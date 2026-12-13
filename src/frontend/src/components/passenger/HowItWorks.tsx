const STEPS = [
  { title: 'Busca tu viaje', text: 'Elige de dónde sales, a dónde vas y la fecha.' },
  { title: 'Elige tu asiento', text: 'Toca tu lugar en el plano del vehículo. Lo retenemos 10 minutos mientras completas tus datos.' },
  { title: 'Paga con tarjeta', text: 'Pago seguro con Mercado Pago. Tu compra se confirma al instante.' },
  { title: 'Recibe tu pasaje', text: 'Te llega con código QR. Muéstralo desde el celular al abordar.' },
] as const;

export function HowItWorks() {
  return (
    <section aria-labelledby="how-it-works-title" className="mx-auto max-w-container px-page-gutter pb-16 pt-4">
      <h2 id="how-it-works-title" className="font-display text-[clamp(1.5rem,3.5vw,2rem)] font-extrabold tracking-tight text-neutral-900">Cómo comprar tu pasaje</h2>
      <p className="mt-1 text-neutral-600">Son cuatro pasos y puedes hacerlo todo desde el celular.</p>
      <ol className="relative mt-8 grid gap-0 lg:grid-cols-4 lg:gap-8">
        {STEPS.map((step, index) => (
          <li key={step.title} className="relative flex gap-4 pb-8 last:pb-0 lg:block lg:pb-0">
            {index < STEPS.length - 1 ? <span aria-hidden="true" className="absolute left-[19px] top-10 h-[calc(100%-2.5rem)] border-l-2 border-dotted border-primary-600/40 lg:left-12 lg:top-[19px] lg:h-0 lg:w-[calc(100%-3rem+2rem)] lg:border-l-0 lg:border-t-2" /> : null}
            <span aria-hidden="true" className="relative z-[1] grid h-10 w-10 shrink-0 place-items-center rounded-full bg-primary-900 font-display text-base font-extrabold tabular-nums text-white">{index + 1}</span>
            <div className="lg:mt-4">
              <h3 className="font-display text-lg font-bold text-neutral-900"><span className="sr-only">Paso {index + 1}: </span>{step.title}</h3>
              <p className="mt-1 text-sm leading-6 text-neutral-600">{step.text}</p>
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}
