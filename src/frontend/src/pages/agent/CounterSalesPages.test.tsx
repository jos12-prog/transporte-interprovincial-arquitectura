import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { StaffShell } from '@/layouts/StaffShell';
import { getStaffAgencies } from '@/api/identity';
import { createCounterSale, downloadCounterSalePdf, getCounterDepartures, getCounterSaleDetail, getCounterSales, type CounterSalesDashboard } from '@/api/counter-sales';
import { getTripSeatMap } from '@/api/reservations';
import { CounterSalePage, CounterSalesDashboardPage, CounterSalesOperationsPage } from './CounterSalesPages';

jest.mock('@/api/identity', () => ({ ...jest.requireActual('@/api/identity'), getStaffAgencies: jest.fn() }));
jest.mock('@/api/counter-sales', () => ({
  ...jest.requireActual('@/api/counter-sales'),
  getCounterDepartures: jest.fn(), createCounterSale: jest.fn(), getCounterSales: jest.fn(), getCounterSaleDetail: jest.fn(), downloadCounterSalePdf: jest.fn(),
}));
jest.mock('@/api/reservations', () => ({ ...jest.requireActual('@/api/reservations'), getTripSeatMap: jest.fn() }));
jest.mock('@/components/seats/SeatLayoutView', () => ({
  SeatLayoutView: ({ seats, onSeatToggle }: { seats: { number: number }[]; onSeatToggle?: (number: number) => void }) => (
    <div>{seats.map(seat => <button key={seat.number} onClick={() => onSeatToggle?.(seat.number)} type="button">Asiento {seat.number}, Libre</button>)}</div>
  ),
}));

const token = 'agent-token';
const agencyId = 'agency-test';
const tripId = 'trip-test';
const departure = {
  tripId, origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2099-11-25T11:00:00Z', arrivalAtUtc: '2099-11-25T12:00:00Z',
  vehicleDisplayName: 'Toyota Avanza', vehicleModelName: 'Avanza', price: 10, currency: 'PEN',
  occupiedSeats: 2, availableSeats: 4, capacity: 6, isCancelled: false,
};
const sale = {
  saleId: 'sale-1', saleCode: 'RA-V000001', tripId, agencyId, agentUserId: 'agent-1', unitPrice: 10,
  seatCount: 1, totalAmount: 10, currency: 'PEN', paymentMethod: 'Cash' as const, amountReceived: 10, change: 0,
  status: 'Issued', createdAtUtc: '2026-11-27T15:00:00Z', tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 1, code: 'RA-T000001', status: 'Issued', passengerFirstNames: 'Ana', passengerLastNames: 'Quispe', passengerDni: null, floor: 1 }],
};
const seatMap = {
  tripId, vehicleDisplayName: 'Toyota Avanza', seats: [1, 2, 3, 4, 5, 6].map(number => ({
    tripSeatId: `seat-${number}`, number, row: Math.ceil(number / 2), column: number % 2 ? 3 : 1, floor: 1, status: 'Available' as const,
  })),
};
const session = { accessToken: token, expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'agent-1', role: 'agent' as const, fullName: 'Agente de prueba' } };

function LocationProbe() {
  const location = useLocation();
  return <output data-testid="location">{location.pathname}{location.search}</output>;
}

function renderAgent(path = '/agente', dashboard: CounterSalesDashboard = { departures: [departure], summary: { totalSold: 20, currency: 'PEN', issuedTickets: 2, totalsByMethod: { Cash: 20 }, nextDepartureAtUtc: departure.departureAtUtc } }) {
  jest.mocked(getStaffAgencies).mockResolvedValue([{ agencyId, agencyName: 'Terminal Huamanga', companyName: 'Andes Express', city: 'Ayacucho' }]);
  jest.mocked(getCounterDepartures).mockResolvedValue(dashboard);
  jest.mocked(getTripSeatMap).mockResolvedValue(seatMap);
  return render(<MemoryRouter initialEntries={[path]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><LocationProbe /><AuthProvider initialSession={session}><Routes><Route element={<StaffShell role="Agente" />} path="/agente"><Route element={<CounterSalesDashboardPage />} index /><Route element={<CounterSalePage />} path="venta/:tripId" /><Route element={<CounterSalesOperationsPage />} path="operaciones" /></Route></Routes></AuthProvider></MemoryRouter>);
}

async function waitForSalePage(date?: string) {
  await waitFor(() => expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, date ?? expect.any(String)));
  return screen.findByRole('heading', { name: 'Venta de pasajes' }, { timeout: 5000 });
}

describe('flujo de venta en ventanilla', () => {
  beforeEach(() => { jest.clearAllMocks(); window.sessionStorage.clear(); });

  it('muestra salidas, datos del vehículo y ocupación, y enlaza a vender', async () => {
    renderAgent();
    expect(await screen.findByRole('heading', { name: 'Salidas de la agencia' })).toBeInTheDocument();
    expect(await screen.findByText('Toyota Avanza')).toBeInTheDocument();
    expect(screen.getByText(/Avanza · 6 asientos/)).toBeInTheDocument();
    expect(await screen.findByText('33%')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Vender viaje a Huanta' }));
    expect(await screen.findByRole('heading', { name: 'Venta de pasajes' })).toBeInTheDocument();
  });

  it('conserva la fecha seleccionada al navegar con Vender y F2', async () => {
    const firstRender = renderAgent();
    const date = screen.getByLabelText('Fecha');
    fireEvent.change(date, { target: { value: '2099-11-25' } });
    await waitFor(() => expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, '2099-11-25'));
    fireEvent.click(await screen.findByRole('button', { name: 'Vender viaje a Huanta' }));
    expect(await screen.findByTestId('location')).toHaveTextContent(`/agente/venta/${tripId}?fecha=2099-11-25`);

    firstRender.unmount();
    renderAgent();
    fireEvent.change(screen.getByLabelText('Fecha'), { target: { value: '2099-11-25' } });
    await waitFor(() => expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, '2099-11-25'));
    await screen.findByRole('button', { name: 'Vender viaje a Huanta' });
    fireEvent.keyDown(window, { key: 'F2' });
    expect(await screen.findByTestId('location')).toHaveTextContent(`/agente/venta/${tripId}?fecha=2099-11-25`);
  });

  it('carga salida, precio y ruta de una fecha seleccionada distinta de hoy y permite iniciar el cobro', async () => {
    renderAgent(`/agente/venta/${tripId}?fecha=2099-11-25`);
    // StaffShell asigna la agencia después del primer render y la página recarga; esperar esa carga evita la carrera en CI.
    await waitFor(() => expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, '2099-11-25'));
    expect(await screen.findByRole('heading', { name: 'Venta de pasajes' }, { timeout: 5000 })).toBeInTheDocument();
    expect(await screen.findByText('Ruta: Ayacucho – Huanta')).toBeInTheDocument();
    expect(screen.getByText(/Precio: S\/\s*10\.00/)).toBeInTheDocument();
    expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, '2099-11-25');
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.change(screen.getByLabelText('Nombres asiento 1'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos asiento 1'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Celular asiento 1'), { target: { value: '987654321' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    expect(screen.getByRole('heading', { name: /Total/ })).toHaveTextContent('S/ 10.00');
  });

  it('explica que la salida no está disponible y no permite cobrar', async () => {
    renderAgent(`/agente/venta/${tripId}?fecha=2099-11-25`, { departures: [], summary: { totalSold: 0, currency: 'PEN', issuedTickets: 0, totalsByMethod: {}, nextDepartureAtUtc: null } });
    await waitFor(() => expect(getCounterDepartures).toHaveBeenCalledWith(token, agencyId, '2099-11-25'));
    expect(await screen.findByRole('button', { name: /Volver a ventanilla/ }, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('No encontramos esta salida. Vuelve a la ventanilla.');
    expect(screen.queryByText(/S\/\s*0\.00/)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cobrar' })).toBeDisabled();
    expect(createCounterSale).not.toHaveBeenCalled();
  });

  it('selecciona asientos, registra pasajero, cobra y muestra la emisión', async () => {
    jest.mocked(createCounterSale).mockResolvedValue(sale);
    jest.mocked(downloadCounterSalePdf).mockResolvedValue(new Blob(['%PDF-test'], { type: 'application/pdf' }));
    const open = jest.spyOn(window, 'open').mockReturnValue(null);
    Object.defineProperty(URL, 'createObjectURL', { configurable: true, value: jest.fn(() => 'blob:ticket-pdf') });
    Object.defineProperty(URL, 'revokeObjectURL', { configurable: true, value: jest.fn() });
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    // StaffShell puede reasignar la agencia después del primer render y recargar la venta; esperar al mapa evita la carrera.
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    expect(screen.queryByRole('radio', { name: /Un solo nombre para todos/ })).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Nombres asiento 1'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos asiento 1'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Celular asiento 1'), { target: { value: '987654321' } });
    expect(screen.getByLabelText('DNI asiento 1')).not.toBeRequired();
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    expect(screen.getByRole('button', { name: 'Yape / Plin' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Yape / Plin' }));
    expect(screen.getByRole('button', { name: 'Yape / Plin' })).toHaveAttribute('aria-pressed', 'true');
    fireEvent.click(screen.getByRole('button', { name: /Efectivo/ }));
    fireEvent.change(screen.getByLabelText('Monto recibido'), { target: { value: '10' } });
    fireEvent.keyDown(window, { key: 'F9' });
    expect(await screen.findByText('RA-V000001')).toBeInTheDocument();
    expect(screen.getByText('RA-T000001')).toBeInTheDocument();
    expect(screen.getByText(/1 pasaje emitido · Efectivo/)).toBeInTheDocument();
    expect(createCounterSale).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({ paymentMethod: 'Cash', whatsappConsent: true, tripSeatIds: ['seat-1'], passengers: [{ dni: null, firstNames: 'Ana', lastNames: 'Quispe', phone: '987654321' }] }));
    expect(screen.getByRole('button', { name: /Imprimir \/ descargar PDF/ })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Imprimir \/ descargar PDF/ }));
    await waitFor(() => expect(downloadCounterSalePdf).toHaveBeenCalledWith(token, agencyId, sale.saleId));
    expect(open).toHaveBeenCalled();
    open.mockRestore();
  });

  it('marca el celular como obligatorio e inválido si no cumple el formato', async () => {
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    // StaffShell puede reasignar la agencia después del primer render y recargar la venta; esperar al mapa evita la carrera.
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    const phone = screen.getByLabelText('Celular asiento 1');
    expect(phone).toBeRequired();
    fireEvent.change(phone, { target: { value: '8123' } });
    expect(phone).toBeInvalid();
  });

  it('usa los datos del titular para todos los asientos y los copia al volver al modo individual', async () => {
    const twoTicketSale = { ...sale, seatCount: 2, totalAmount: 20, tickets: [sale.tickets[0], { ...sale.tickets[0], reservationSeatId: 'reservation-seat-2', seatNumber: 2, code: 'RA-T000002' }] };
    jest.mocked(createCounterSale).mockResolvedValue(twoTicketSale);
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    // StaffShell puede reasignar la agencia después del primer render y recargar la venta; esperar al mapa evita la carrera.
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 2, Libre' }));
    expect(screen.getByRole('radio', { name: /Un pasajero por asiento/ })).toBeChecked();
    fireEvent.click(screen.getByRole('radio', { name: /Un solo nombre para todos/ }));
    expect(screen.getByText('Estos datos se usarán en los 2 asientos (1 y 2).')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Nombres titular'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos titular'), { target: { value: 'Quispe' } });
    const phone = screen.getByLabelText('Celular titular');
    fireEvent.change(phone, { target: { value: '8123' } });
    expect(phone).toBeInvalid();
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    expect(createCounterSale).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('radio', { name: /Un pasajero por asiento/ }));
    expect(screen.getByLabelText('Nombres asiento 1')).toHaveValue('Ana');
    expect(screen.getByLabelText('Apellidos asiento 2')).toHaveValue('Quispe');
    fireEvent.click(screen.getByRole('radio', { name: /Un solo nombre para todos/ }));
    fireEvent.change(screen.getByLabelText('Celular titular'), { target: { value: '987654321' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    fireEvent.change(screen.getByLabelText('Monto recibido'), { target: { value: '20' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    await waitFor(() => expect(createCounterSale).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({
      tripSeatIds: ['seat-1', 'seat-2'],
      passengers: [
        { dni: null, firstNames: 'Ana', lastNames: 'Quispe', phone: '987654321' },
        { dni: null, firstNames: 'Ana', lastNames: 'Quispe', phone: '987654321' },
      ],
    })));
    expect(await screen.findByText('2 pasajes emitidos · Efectivo · RA-V000001')).toBeInTheDocument();
    expect(screen.getAllByText('Pasaje enviado por WhatsApp a 9•• ••• 321')).toHaveLength(1);
  });

  it('al reducir a un asiento oculta las opciones de modo y conserva los datos individuales', async () => {
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    // StaffShell puede reasignar la agencia después del primer render y recargar la venta; esperar al mapa evita la carrera.
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.change(screen.getByLabelText('Nombres asiento 1'), { target: { value: 'Ana' } });
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 2, Libre' }));
    fireEvent.click(screen.getByRole('radio', { name: /Un solo nombre para todos/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 2, Libre' }));
    expect(screen.queryByRole('radio', { name: /Un solo nombre para todos/ })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Nombres asiento 1')).toHaveValue('Ana');
  });

  it('cancela el flujo de venta con Esc y regresa a la ventanilla', async () => {
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(await screen.findByRole('heading', { name: 'Salidas de la agencia' })).toBeInTheDocument();
  });

  it('envía el consentimiento WhatsApp marcado por defecto y muestra el teléfono enmascarado', async () => {
    jest.mocked(createCounterSale).mockResolvedValue(sale);
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }, { timeout: 5000 }));
    fireEvent.change(screen.getByLabelText('Nombres asiento 1'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos asiento 1'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Celular asiento 1'), { target: { value: '987654321' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    const consent = screen.getByRole('checkbox', { name: 'El pasajero acepta recibir su pasaje por WhatsApp' });
    expect(consent).toBeChecked();
    fireEvent.change(screen.getByLabelText('Monto recibido'), { target: { value: '10' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    await waitFor(() => expect(createCounterSale).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({ whatsappConsent: true })));
    expect(await screen.findByText('Pasaje enviado por WhatsApp a 9•• ••• 321', undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.queryByText('987654321')).not.toBeInTheDocument();
  });

  it('permite rechazar WhatsApp y lo muestra en el resultado de la venta', async () => {
    jest.mocked(createCounterSale).mockResolvedValue(sale);
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }, { timeout: 5000 }));
    fireEvent.change(screen.getByLabelText('Nombres asiento 1'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos asiento 1'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Celular asiento 1'), { target: { value: '987654321' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    fireEvent.click(screen.getByRole('checkbox', { name: 'El pasajero acepta recibir su pasaje por WhatsApp' }));
    fireEvent.change(screen.getByLabelText('Monto recibido'), { target: { value: '10' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    await waitFor(() => expect(createCounterSale).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({ whatsappConsent: false })));
    expect(await screen.findByText('No se envió por WhatsApp', undefined, { timeout: 5000 })).toBeInTheDocument();
  });

  it('muestra un aviso enmascarado por cada celular distinto de la venta', async () => {
    const twoTicketSale = { ...sale, seatCount: 2, totalAmount: 20, tickets: [sale.tickets[0], { ...sale.tickets[0], reservationSeatId: 'reservation-seat-2', seatNumber: 2, code: 'RA-T000002' }] };
    jest.mocked(createCounterSale).mockResolvedValue(twoTicketSale);
    renderAgent(`/agente/venta/${tripId}`);
    await waitForSalePage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }, { timeout: 5000 }));
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 2, Libre' }));
    for (const [seat, firstNames, phone] of [[1, 'Ana', '987654321'], [2, 'Luis', '912345678']] as const) {
      fireEvent.change(screen.getByLabelText(`Nombres asiento ${seat}`), { target: { value: firstNames } });
      fireEvent.change(screen.getByLabelText(`Apellidos asiento ${seat}`), { target: { value: 'Quispe' } });
      fireEvent.change(screen.getByLabelText(`Celular asiento ${seat}`), { target: { value: phone } });
    }
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    expect(screen.getByRole('checkbox', { name: 'El pasajero acepta recibir su pasaje por WhatsApp' })).toBeChecked();
    fireEvent.change(screen.getByLabelText('Monto recibido'), { target: { value: '20' } });
    fireEvent.click(screen.getByRole('button', { name: /Cobrar/ }));
    await waitFor(() => expect(createCounterSale).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({ whatsappConsent: true })));
    expect(await screen.findByText('Pasaje enviado por WhatsApp a 9•• ••• 321', undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(await screen.findByText('Pasaje enviado por WhatsApp a 9•• ••• 678', undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.queryByText('987654321')).not.toBeInTheDocument();
    expect(screen.queryByText('912345678')).not.toBeInTheDocument();
  });

  it('muestra operaciones y filtros propios del agente', async () => {
    jest.mocked(getCounterSales).mockResolvedValue({ date: '2026-11-27', sales: [{
      saleId: 'sale-1', saleCode: 'RA-V000001', createdAtUtc: '2026-11-27T15:00:00Z', mainPassenger: 'Ana Quispe',
      tripId, departureAtUtc: departure.departureAtUtc, destination: 'Huanta', seatNumbers: [1], method: 'Cash', totalAmount: 10, currency: 'PEN', status: 'Issued',
    }], totalSold: 10, currency: 'PEN', totalsByMethod: { Cash: 10 }, ticketsIssued: 1 });
    jest.mocked(getCounterSaleDetail).mockResolvedValue({ sale, items: [{
      saleId: sale.saleId, saleCode: sale.saleCode, createdAtUtc: sale.createdAtUtc, mainPassenger: 'Ana Quispe', tripId,
      departureAtUtc: departure.departureAtUtc, destination: 'Huanta', seatNumbers: [1], method: 'Cash', totalAmount: 10, currency: 'PEN', status: 'Issued',
    }] });
    renderAgent('/agente/operaciones');
    expect(await screen.findByText('RA-V000001')).toBeInTheDocument();
    expect(screen.getByText('Ana Quispe')).toBeInTheDocument();
    await waitFor(() => expect(getCounterSales).toHaveBeenCalledWith(token, agencyId, expect.objectContaining({ date: expect.any(String) })));
    fireEvent.click(screen.getByRole('button', { name: 'Ver detalle de venta RA-V000001' }));
    const dialog = await screen.findByRole('dialog', { name: 'Detalle de venta' });
    expect(dialog).toBeInTheDocument();
    expect(within(dialog).getByText('RA-T000001')).toBeInTheDocument();
    expect(within(dialog).getByText('Método')).toBeInTheDocument();
    expect(within(dialog).getByText('Efectivo')).toBeInTheDocument();
    expect(screen.getByText('Emitido')).toBeInTheDocument();
    expect(screen.getByText(/06:00 Huanta/)).toBeInTheDocument();
    expect(screen.getByText(/06:00 Huanta/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Descargar PDF de venta RA-V000001' })).toBeInTheDocument();
  });
});
