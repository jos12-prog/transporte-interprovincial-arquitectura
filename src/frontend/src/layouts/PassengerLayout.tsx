import { useCallback, useEffect, useRef, useState } from 'react';
import { Bell, ChevronDown, CircleHelp, Search, Sparkles, Ticket, UserRound } from 'lucide-react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import logoMark from '@/assets/brand/logo-mark.svg';
import { useAuth } from '@/auth/AuthContext';
import { roleLabel } from '@/api/identity';
import { AssistantPanel } from '@/components/passenger/AssistantPanel';

export function PassengerLayout() {
  const { session, signOut } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  const navigate = useNavigate();
  const location = useLocation();
  // En asientos, datos y pago la barra de resumen ocupa el borde inferior en móvil: se oculta la navegación inferior.
  const checkoutFlow = /^\/pasajero\/(viajes\/[^/]+\/asientos|reservas\/[^/]+\/(pasajeros|pago|emitido))\/?$/.test(location.pathname);
  const searchActive = !location.pathname.startsWith('/pasajero/pasajes') && location.pathname !== '/ayuda';
  const closeAssistant = useCallback(() => setAssistantOpen(false), []);

  useEffect(() => {
    if (!menuOpen) return;
    const onPointerDown = (event: PointerEvent) => {
      if (!menuRef.current?.contains(event.target as Node)) setMenuOpen(false);
    };
    const onKeyDown = (event: KeyboardEvent) => { if (event.key === 'Escape') setMenuOpen(false); };
    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => { document.removeEventListener('pointerdown', onPointerDown); document.removeEventListener('keydown', onKeyDown); };
  }, [menuOpen]);

  function logout() {
    signOut();
    setMenuOpen(false);
    navigate('/pasajero/login', { replace: true, state: null });
  }

  const focusRing = 'focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';
  const topLink = (active: boolean) => `inline-flex min-h-11 items-center whitespace-nowrap rounded-button px-3 text-sm transition-colors duration-fast ease-out ${focusRing} ${active ? 'bg-primary-50 font-semibold text-primary-800' : 'text-neutral-600 hover-fine:bg-neutral-50 hover-fine:text-neutral-900'}`;
  const bottomLink = (active: boolean) => `flex min-h-14 flex-col items-center justify-center gap-0.5 rounded-button text-center text-[11px] leading-tight min-[360px]:text-xs transition-transform duration-press ease-brand-out active:scale-[.94] ${focusRing} ${active ? 'font-semibold text-primary-700' : 'text-neutral-600'}`;
  const menuItem = `flex min-h-11 w-full items-center rounded-button px-3 text-left text-sm ${focusRing}`;

  return (
    <div className="min-h-screen bg-neutral-50">
      <header className="sticky top-0 z-30 border-b border-neutral-200 bg-white">
        <div className="mx-auto flex h-16 max-w-container items-center justify-between gap-3 px-page-gutter">
          <Link className={`flex shrink-0 items-center gap-2 rounded-button font-display text-xl font-extrabold tracking-tight ${focusRing}`} to="/pasajero" aria-label="RutaAndina, inicio de pasajero">
            <img className="h-9 w-9" src={logoMark} alt="" width={36} height={36} /><span>Ruta<span className="text-primary-700">Andina</span></span>
          </Link>
          <nav aria-label="Navegación de pasajero" className="ml-4 mr-auto hidden items-center gap-1 sm:flex">
            <Link aria-current={searchActive ? 'page' : undefined} className={topLink(searchActive)} to="/pasajero">Buscar viajes</Link>
            <NavLink className={({ isActive }) => topLink(isActive)} to="/pasajero/pasajes">Mis viajes</NavLink>
            <NavLink className={({ isActive }) => topLink(isActive)} to="/ayuda">Ayuda</NavLink>
          </nav>
          <button className={`ml-auto hidden h-11 w-11 place-items-center rounded-button border border-neutral-200 text-neutral-600 sm:ml-0 sm:grid ${focusRing}`} aria-label="Notificaciones" type="button"><Bell aria-hidden="true" size={18} /></button>
          <div className="relative" ref={menuRef}>
            <button id="menu-usuario" aria-label={`Mi cuenta: ${session?.user.fullName ?? session?.user.email ?? (session ? roleLabel(session.user.role) : 'invitado')}`} className={`flex min-h-11 items-center gap-2 rounded-pill border border-neutral-200 bg-white px-2 text-sm text-neutral-700 transition-colors duration-fast ease-out hover-fine:bg-neutral-50 sm:px-3 ${focusRing}`} type="button" aria-expanded={menuOpen} aria-haspopup="menu" onClick={() => setMenuOpen(open => !open)}>
              <span className="grid h-7 w-7 place-items-center rounded-full bg-primary-100 text-xs font-bold text-primary-800">{(session?.user.fullName ?? 'Mi cuenta').split(/\s+/).map(part => part[0]).slice(0, 2).join('').toUpperCase()}</span><span className="hidden max-w-[10rem] truncate sm:inline md:max-w-[7rem] lg:max-w-[10rem]">{session?.user.fullName ?? (session ? roleLabel(session.user.role) : 'Mi cuenta')}</span><ChevronDown aria-hidden="true" className="text-neutral-500" size={16} />
            </button>
            {menuOpen ? <div role="menu" aria-labelledby="menu-usuario" className="absolute right-0 top-[calc(100%+8px)] z-30 min-w-52 origin-top-right motion-safe:animate-menu-in rounded-card border border-neutral-200 bg-white p-2 shadow-layered">
              {session ? <><div className="border-b border-neutral-200 px-3 py-2"><b className="block truncate text-sm text-neutral-900">{session.user.fullName ?? session.user.email ?? 'Mi cuenta'}</b><span className="block truncate text-xs text-neutral-600">{session.user.email ?? roleLabel(session.user.role)}</span></div><Link role="menuitem" className={`${menuItem} text-neutral-900 hover-fine:bg-neutral-50`} to="/pasajero/pasajes" onClick={() => setMenuOpen(false)}>Mis viajes</Link><button role="menuitem" type="button" className={`${menuItem} text-danger-700 hover-fine:bg-danger-50`} onClick={logout}>Cerrar sesión</button></> : <><Link role="menuitem" className={`${menuItem} text-neutral-900 hover-fine:bg-neutral-50`} to="/pasajero/login" onClick={() => setMenuOpen(false)}>Iniciar sesión</Link><Link role="menuitem" className={`${menuItem} text-neutral-900 hover-fine:bg-neutral-50`} to="/pasajero/registro" onClick={() => setMenuOpen(false)}>Crear cuenta</Link></>}
            </div> : null}
          </div>
        </div>
      </header>
      <main className="min-h-[calc(100vh-72px)]">
        <Outlet />
      </main>
      <footer className={`border-t border-neutral-200 bg-white py-5 text-xs text-neutral-600 sm:pb-5 ${checkoutFlow ? 'pb-5' : 'pb-[calc(5.5rem+env(safe-area-inset-bottom))]'}`}><div className="mx-auto flex max-w-container flex-col gap-3 px-page-gutter sm:flex-row sm:justify-between"><span>© 2026 RutaAndina · Ayacucho, Perú</span><span className="flex flex-wrap gap-x-4"><Link className={`inline-flex min-h-11 items-center rounded-button hover-fine:text-primary-700 sm:min-h-0 ${focusRing}`} to="#terminos">Términos</Link><Link className={`inline-flex min-h-11 items-center rounded-button hover-fine:text-primary-700 sm:min-h-0 ${focusRing}`} to="#privacidad">Privacidad</Link><Link className={`inline-flex min-h-11 items-center rounded-button hover-fine:text-primary-700 sm:min-h-0 ${focusRing}`} to="#libro">Libro de reclamaciones</Link></span></div></footer>
      {checkoutFlow ? null : <button type="button" onClick={() => setAssistantOpen(true)} className={`fixed bottom-[calc(5.5rem+env(safe-area-inset-bottom))] right-4 z-30 inline-flex min-h-12 items-center gap-2 rounded-pill bg-primary-800 px-4 text-sm font-bold text-white shadow-layered transition-transform duration-press ease-brand-out hover:bg-primary-900 active:scale-[.97] sm:bottom-6 ${focusRing}`}><Sparkles aria-hidden="true" size={18} />Asistente</button>}
      {!checkoutFlow && assistantOpen ? <AssistantPanel onClose={closeAssistant} /> : null}
      {checkoutFlow ? null : <nav aria-label="Navegación inferior pasajero" className="fixed inset-x-0 bottom-0 z-20 grid grid-cols-4 gap-1 border-t border-neutral-200 bg-white px-2 pb-[max(.5rem,env(safe-area-inset-bottom))] pt-2 sm:hidden">
        <Link aria-current={searchActive ? 'page' : undefined} to="/pasajero" className={bottomLink(searchActive)}><Search aria-hidden="true" size={20} />Buscar viajes</Link>
        <NavLink to="/pasajero/pasajes" className={({ isActive }) => bottomLink(isActive)}><Ticket aria-hidden="true" size={20} />Mis viajes</NavLink>
        <NavLink to="/ayuda" className={({ isActive }) => bottomLink(isActive)}><CircleHelp aria-hidden="true" size={20} />Ayuda</NavLink>
        <button type="button" onClick={() => setMenuOpen(open => !open)} className={bottomLink(menuOpen)} aria-controls="menu-usuario" aria-expanded={menuOpen}><UserRound aria-hidden="true" size={20} />Cuenta</button>
      </nav>}
    </div>
  );
}
