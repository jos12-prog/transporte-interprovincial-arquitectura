import { Navigate, Route, Routes } from 'react-router-dom';
import { PassengerLayout } from '@/layouts/PassengerLayout';
import { StaffShell } from '@/layouts/StaffShell';
import { RoleLanding } from '@/pages/RoleLanding';
import { TripResultsPage } from '@/pages/TripResultsPage';
import { TripSearchPage } from '@/pages/TripSearchPage';
import { SeatSelectionPage } from '@/pages/SeatSelectionPage';
import { LoginPage } from '@/pages/auth/LoginPage';
import { RegisterPage } from '@/pages/auth/RegisterPage';
import { RequireRole } from '@/auth/RequireRole';
import { PlatformAdminPage } from '@/pages/admin/PlatformAdminPage';
import { AgencyCatalogPage } from '@/pages/admin/AgencyCatalogPage';
import { CounterSalePage, CounterSalesDashboardPage, CounterSalesOperationsPage } from '@/pages/agent/CounterSalesPages';
import { PassengerDetailsPage, PassengerPurchaseCompletePage, PaymentPage } from '@/pages/PassengerCheckoutPages';
import { PassengerTripsPage } from '@/pages/PassengerTripsPage';
import { PassengerHelpPage } from '@/pages/PassengerHelpPage';
import { SessionExpiryBoundary } from '@/auth/SessionExpiryBoundary';

export function AppRoutes() {
  return (
    <>
    <SessionExpiryBoundary />
    <Routes>
      <Route path="/" element={<Navigate to="/pasajero" replace />} />
      <Route path="/pasajero/login" element={<LoginPage />} />
      <Route path="/pasajero/registro" element={<RegisterPage />} />
      <Route path="/personal/login" element={<LoginPage staff />} />
      <Route path="/ayuda" element={<PassengerLayout />}><Route index element={<PassengerHelpPage />} /></Route>
      <Route path="/pasajero" element={<PassengerLayout />}>
        <Route index element={<TripSearchPage />} />
        <Route path="resultados" element={<TripResultsPage />} />
        <Route element={<RequireRole allowed={['passenger']} />}>
          <Route path="viajes/:tripId/asientos" element={<SeatSelectionPage />} />
          <Route path="reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} />
          <Route path="reservas/:reservationId/pago" element={<PaymentPage />} />
          <Route path="reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} />
          <Route path="pasajes" element={<PassengerTripsPage />} />
        </Route>
        <Route path="*" element={<RoleLanding title="Pasajero" />} />
      </Route>
      <Route element={<RequireRole allowed={['agent']} />}>
        <Route path="/agente" element={<StaffShell role="Agente/Vendedor" />}>
          <Route index element={<CounterSalesDashboardPage />} />
          <Route path="venta" element={<Navigate to="/agente" replace />} />
          <Route path="venta/:tripId" element={<CounterSalePage />} />
          <Route path="operaciones" element={<CounterSalesOperationsPage />} />
          <Route path="*" element={<RoleLanding title="Agente/Vendedor" />} />
        </Route>
      </Route>
      <Route element={<RequireRole allowed={['agency_admin']} />}>
        <Route path="/admin-agencia" element={<StaffShell role="Administrador de Agencia" />}>
          <Route index element={<AgencyCatalogPage section="routes" />} />
          <Route path="rutas" element={<AgencyCatalogPage section="routes" />} />
          <Route path="vehiculos" element={<AgencyCatalogPage section="vehicles" />} />
          <Route path="viajes" element={<AgencyCatalogPage section="trips" />} />
          <Route path="tarifas" element={<AgencyCatalogPage section="fares" />} />
          <Route path="*" element={<RoleLanding title="Administrador de Agencia" />} />
        </Route>
      </Route>
      <Route element={<RequireRole allowed={['super_admin']} />}>
        <Route path="/superadmin" element={<StaffShell role="Superadministrador" />}>
          <Route index element={<PlatformAdminPage />} />
          <Route path="*" element={<PlatformAdminPage />} />
        </Route>
      </Route>
      <Route path="*" element={<RoleLanding title="Página no encontrada" />} />
    </Routes>
    </>
  );
}
