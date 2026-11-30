import type { PropsWithChildren } from 'react';
import mark from '@/assets/brand/logo-mark.svg';

export function AuthCard({ title, description, children, passengerBrand = false }: PropsWithChildren<{ title: string; description: string; passengerBrand?: boolean }>) {
  return (
    <section className="rounded-modal border border-white/[.10] bg-[rgba(5,27,23,.88)] p-6 shadow-auth backdrop-blur-[20px] sm:p-8">
      {passengerBrand ? <div className="mb-5 flex items-center gap-2.5" aria-label="RutaAndina">
        <img src={mark} alt="" aria-hidden="true" className="h-10 w-10 object-contain" />
        <span className="font-display text-[20px] font-extrabold tracking-tight text-white">Ruta<span className="text-accent-500">Andina</span></span>
      </div> : null}
      <h2 className="font-display text-2xl font-semibold tracking-tight text-white">{title}</h2>
      <p className="mt-2 text-sm leading-6 text-white/70">{description}</p>
      <div className="mt-7">{children}</div>
    </section>
  );
}
