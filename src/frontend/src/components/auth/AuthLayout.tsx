import type { PropsWithChildren } from 'react';
import { MapPin } from 'lucide-react';
import logo from '@/assets/brand/logo-horizontal.svg';
import background from '@/assets/auth/fondo.jpg';

type AuthLayoutVariant = 'staff' | 'passenger-login' | 'passenger-register';

export function AuthLayout({ children, eyebrow, variant = 'staff' }: PropsWithChildren<{ eyebrow?: string; variant?: AuthLayoutVariant }>) {
  const passenger = variant !== 'staff';
  const registration = variant === 'passenger-register';
  return (
    <main className={`relative isolate flex min-h-screen items-center justify-center overflow-x-hidden px-4 py-16 text-white sm:px-8 ${registration ? 'bg-[#042a25]' : 'bg-neutral-900'}`}>
      {!registration ? <img src={background} alt="" aria-hidden="true" className="absolute inset-0 -z-20 h-full w-full object-cover" /> : null}
      {registration ? <div aria-hidden="true" className="absolute inset-0 -z-10 bg-[radial-gradient(ellipse_at_50%_45%,rgba(13,88,73,.34),transparent_58%),linear-gradient(135deg,#031d19_0%,#063f36_54%,#04251f_100%)]" /> : (
        <div aria-hidden="true" className={`absolute inset-0 -z-10 ${passenger ? 'bg-[linear-gradient(180deg,rgba(3,18,16,.22)_0%,rgba(3,18,16,.05)_38%,rgba(3,18,16,.32)_100%),linear-gradient(90deg,rgba(6,40,34,.28),rgba(6,40,34,.08)_48%,rgba(6,40,34,.12))]' : 'bg-[radial-gradient(ellipse_at_50%_48%,rgba(8,26,23,.52),rgba(8,26,23,.86)_72%),linear-gradient(180deg,rgba(6,35,30,.28),rgba(6,35,30,.72))]'}`} />
      )}
      {!passenger ? <LinkBrand logo={logo} /> : null}
      <div className={`w-full animate-auth-enter ${registration ? 'max-w-[520px]' : passenger ? 'max-w-[420px]' : 'max-w-[440px] sm:max-w-[480px]'}`}>
        {!passenger && eyebrow ? <div className="mb-4 text-center text-xs font-semibold uppercase tracking-[.16em] text-white/70">{eyebrow}</div> : null}
        {children}
      </div>
      {passenger ? <PassengerCaption /> : <p className="absolute bottom-5 left-6 hidden text-sm text-white/65 sm:block">● Ayacucho, Perú</p>}
      <p className="absolute bottom-5 right-6 hidden text-sm text-white/55 sm:block">© 2026 RutaAndina · Ayacucho, Perú</p>
    </main>
  );
}

function PassengerCaption() {
  return (
    <div className="absolute bottom-5 left-6 hidden text-[13px] text-white/85 sm:grid sm:gap-2">
      <div className="flex items-center gap-2 font-medium"><MapPin aria-hidden="true" size={14} className="text-accent-500" />Carretera interprovincial · Ayacucho</div>
      <div aria-hidden="true" className="ml-[22px] flex gap-1.5">{[0, 1, 2, 3].map(dot => <i key={dot} className="h-0.5 w-7 rounded-full bg-white/35" />)}</div>
    </div>
  );
}

function LinkBrand({ logo }: { logo: string }) {
  return <a href="/pasajero" className="absolute left-5 top-5 rounded bg-white px-3 py-2 sm:left-8 sm:top-8" aria-label="RutaAndina, ir al inicio"><img src={logo} alt="RutaAndina" className="h-8 w-auto" /></a>;
}
