import { useEffect, useRef, useState } from 'react';
import { Bell, ChevronDown, Menu, Search, Ticket, CircleHelp } from 'lucide-react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import logoMark from '@/assets/brand/logo-mark.svg';
import { useAuth } from '@/auth/AuthContext';
import { roleLabel } from '@/api/identity';

export function PassengerLayout() {
  const { session, signOut } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  const navigate = useNavigate();
  const location = useLocation();
  const searchActive = !location.pathname.startsWith('/pasajero/pasajes') && location.pathname !== '/ayuda';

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

  return (
    <div className="min-h-screen bg-neutral-50">
      <header className="sticky top-0 z-30 border-b border-neutral-200/80 bg-white/90 backdrop-blur-md">
        <div className="mx-auto flex h-16 max-w-container items-center justify-between px-page-gutter">
          <Link className="flex shrink-0 items-center gap-2 font-display text-xl font-extrabold tracking-tight" to="/pasajero" aria-label="RutaAndina, inicio de pasajero">
            <img className="h-9 w-9" src={logoMark} alt="" /><span>Ruta<span className="text-primary-700">Andina</span></span>
          </Link>
          <nav aria-label="Navegación de pasajero" className="hidden items-center gap-2 sm:flex">
            <Link aria-current={searchActive ? 'page' : undefined} className={`rounded-xl px-3 py-2 text-sm ${searchActive ? 'bg-primary-50 font-semibold text-primary-700' : 'text-neutral-600 hover:bg-neutral-50'}`} to="/pasajero">Buscar viajes</Link>
            <NavLink className={({ isActive }) => `rounded-xl px-3 py-2 text-sm ${isActive ? 'bg-primary-50 font-semibold text-primary-700' : 'text-neutral-600 hover:bg-neutral-50'}`} to="/pasajero/pasajes">Mis viajes</NavLink>
            <NavLink className={({ isActive }) => `rounded-xl px-3 py-2 text-sm ${isActive ? 'bg-primary-50 font-semibold text-primary-700' : 'text-neutral-600 hover:bg-neutral-50'}`} to="/ayuda">Ayuda</NavLink>
          </nav>
          <button className="hidden h-10 w-10 place-items-center rounded-button border border-neutral-200 text-neutral-600 sm:grid" aria-label="Notificaciones" type="button"><Bell size={18} /></button>
          <div className="relative" ref={menuRef}>
            <button id="menu-usuario" aria-label={`Mi cuenta: ${session?.user.fullName ?? session?.user.email ?? (session ? roleLabel(session.user.role) : 'invitado')}`} className="flex min-h-10 items-center gap-2 rounded-pill border border-neutral-200 px-3 text-sm text-neutral-700 transition-colors duration-150 hover:bg-neutral-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-700" type="button" aria-expanded={menuOpen} aria-haspopup="menu" onClick={() => setMenuOpen(open => !open)}>
              <span className="grid h-7 w-7 place-items-center rounded-full bg-primary-100 text-xs font-bold text-primary-800">{(session?.user.fullName ?? 'Mi cuenta').split(/\s+/).map(part => part[0]).slice(0, 2).join('').toUpperCase()}</span><span className="hidden sm:inline">{session?.user.fullName ?? (session ? roleLabel(session.user.role) : 'Mi cuenta')}</span><ChevronDown aria-hidden="true" className="text-neutral-500" size={16} />
            </button>
            {menuOpen ? <div role="menu" aria-labelledby="menu-usuario" className="absolute right-0 top-[calc(100%+8px)] z-30 min-w-52 origin-top-right animate-menu-in rounded-card border border-neutral-200 bg-white p-2 shadow-layered">
              {session ? <><div className="border-b border-neutral-100 px-3 py-2"><b className="block truncate text-sm text-neutral-900">{session.user.fullName ?? session.user.email ?? 'Mi cuenta'}</b><span className="block truncate text-xs text-neutral-500">{session.user.email ?? roleLabel(session.user.role)}</span></div><Link role="menuitem" className="block rounded-button px-3 py-2 text-sm text-neutral-900 hover:bg-neutral-50" to="/pasajero/pasajes" onClick={() => setMenuOpen(false)}>Mis viajes</Link><button role="menuitem" className="w-full rounded-button px-3 py-2 text-left text-sm text-danger-700 hover:bg-danger-50" onClick={logout}>Cerrar sesión</button></> : <><Link role="menuitem" className="block rounded-button px-3 py-2 text-sm text-neutral-900 hover:bg-neutral-50" to="/pasajero/login" onClick={() => setMenuOpen(false)}>Iniciar sesión</Link><Link role="menuitem" className="block rounded-button px-3 py-2 text-sm text-neutral-900 hover:bg-neutral-50" to="/pasajero/registro" onClick={() => setMenuOpen(false)}>Crear cuenta</Link></>}
            </div> : null}
          </div>
          <button className="rounded-button p-2 text-neutral-600 sm:hidden" type="button" aria-label="Abrir menú">
            <Menu aria-hidden="true" size={20} />
          </button>
        </div>
      </header>
      <main className="min-h-[calc(100vh-72px)] pb-20 sm:pb-0">
        <Outlet />
      </main>
      <footer className="hidden border-t border-neutral-200 py-5 text-xs text-neutral-600 sm:block"><div className="mx-auto flex max-w-container justify-between px-page-gutter"><span>© 2026 RutaAndina · Ayacucho, Perú</span><span className="flex gap-4"><Link to="#terminos">Términos</Link><Link to="#privacidad">Privacidad</Link><Link to="#libro">Libro de reclamaciones</Link></span></div></footer>
      <nav aria-label="Navegación inferior pasajero" className="fixed inset-x-0 bottom-0 z-20 grid grid-cols-4 border-t border-neutral-200 bg-white px-2 py-2 shadow-md sm:hidden">
        <Link aria-current={searchActive ? 'page' : undefined} to="/pasajero" className={`flex flex-col items-center gap-1 py-1 text-xs ${searchActive ? 'font-semibold text-primary-700' : 'text-neutral-600'}`}><Search aria-hidden="true" size={19} />Buscar viajes</Link>
        <NavLink to="/pasajero/pasajes" className={({ isActive }) => `flex flex-col items-center gap-1 py-1 text-xs ${isActive ? 'font-semibold text-primary-700' : 'text-neutral-600'}`}><Ticket aria-hidden="true" size={19} />Mis viajes</NavLink>
        <NavLink to="/ayuda" className={({ isActive }) => `flex flex-col items-center gap-1 py-1 text-xs ${isActive ? 'font-semibold text-primary-700' : 'text-neutral-600'}`}><CircleHelp aria-hidden="true" size={19} />Ayuda</NavLink>
        <button type="button" onClick={() => setMenuOpen(open => !open)} className="flex flex-col items-center gap-1 py-1 text-xs text-neutral-600" aria-controls="menu-usuario" aria-expanded={menuOpen}><Menu aria-hidden="true" size={19} />Cuenta</button>
      </nav>
    </div>
  );
}
