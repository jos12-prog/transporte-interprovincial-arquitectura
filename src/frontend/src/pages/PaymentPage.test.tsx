import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerPurchaseCompletePage, PaymentPage } from '@/pages/PassengerCheckoutPages';
import { fakeObservers, installFakeIntersectionObserver, uninstallFakeIntersectionObserver } from '@/test/fakeIntersectionObserver';
import { mountMercadoPagoCardPayment } from '@/lib/mercadoPagoBrick';
import { getTripContext, saveTripContext } from '@/lib/tripContextSession';

jest.mock('@/lib/mercadoPagoBrick', () => ({ mountMercadoPagoCardPayment: jest.fn() }));

const state = {
  hold: { reservationId: 'reservation-1', holdToken: 'opaque-token', expiresAtUtc: '2099-12-01T10:10:00Z', seatNumbers: [3] },
  trip: { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 },
  search: '?origin=Ayacucho&destination=Huanta&date=2026-12-01',
  passengers: [{ reservationSeatId: 'seat-res-1', documentType: 'Dni' as const, documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }],
  contact: { email: 'ana@example.test', firstName: 'Ana', lastName: 'Quispe' },
};

function response(body: unknown, status = 200) { return { ok: status >= 200 && status < 300, status, json: async () => body, text: async () => '<svg></svg>' }; }

function renderPage() {
  return render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pago', state }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger', fullName: 'Ana Quispe' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pago" element={<PaymentPage />} /><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /><Route path="/pasajero/pasajes" element={<h1>Mis viajes</h1>} /></Routes></AuthProvider></MemoryRouter>);
}

describe('online payment screen', () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn() });
    Object.defineProperty(globalThis, 'crypto', { configurable: true, value: { randomUUID: () => 'request-123' } });
  });
  afterEach(() => { jest.restoreAllMocks(); uninstallFakeIntersectionObserver(); });

  it('muestra la barra compacta «Paso 3 de 4» al salir de vista el stepper', async () => {
    installFakeIntersectionObserver();
    sessionStorage.setItem('ra.hold.reservation-1', 'opaque-token');
    (global.fetch as jest.Mock).mockResolvedValueOnce(response({ publicKey: '', currency: 'PEN', amountUnit: 'decimal', provider: 'Fake' }));
    renderPage();
    expect(await screen.findByRole('heading', { name: 'Pago' })).toBeInTheDocument();
    act(() => fakeObservers[0].trigger(false, -90));
    expect(screen.getByTestId('checkout-top-bar')).not.toHaveAttribute('aria-hidden');
    expect(screen.getByText('Paso 3 de 4', { selector: 'p.tabular-nums' })).toBeVisible();
    expect(screen.getAllByRole('link', { name: 'Editar datos de pasajeros' })).toHaveLength(2);
    act(() => fakeObservers[0].trigger(true, 0));
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');
  });

  it('offers fake gateway outcomes only when API configuration says Fake and routes approved payments', async () => {
    sessionStorage.setItem('ra.hold.reservation-1', 'opaque-token');
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response({ publicKey: '', currency: 'PEN', amountUnit: 'decimal', provider: 'Fake' }))
      .mockResolvedValueOnce(response({ paymentId: 'payment-1', status: 'Approved' }));
    renderPage();
    expect(await screen.findByRole('heading', { name: 'Pago' })).toBeInTheDocument();
    expect(screen.getByText('Paga S/ 10.00 con tarjeta de crédito o débito.')).toBeInTheDocument();
    expect(screen.getByText((_, element) => element?.tagName === 'P' && element.textContent === 'Paso 3 de 4 · Pago')).toBeInTheDocument();
    expect(screen.getByText('Paga seguro con Mercado Pago')).toBeInTheDocument();
    expect(screen.getAllByRole('timer')).toHaveLength(1);
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');
    expect(screen.getByText(/Pago procesado de forma segura por Mercado Pago/)).toBeInTheDocument();
    expect(screen.getByText(/No cierres esta ventana mientras confirmamos tu pago/)).toBeInTheDocument();
    expect(screen.getByText(/resumen de compra/i)).toBeInTheDocument();
    fireEvent.click(await screen.findByRole('button', { name: 'Simular pago aprobado' }));
    expect(await screen.findByRole('heading', { name: /Listo, .*Tu viaje está confirmado/ })).toBeInTheDocument();
    expect(JSON.parse(fetchMock.mock.calls[1][1].body as string)).toEqual({ clientRequestId: expect.any(String), token: 'tkn_test_approve' });
    expect(new Headers(fetchMock.mock.calls[1][1].headers).get('Authorization')).toBe('Bearer passenger-token');
    expect(sessionStorage.getItem('ra.hold.reservation-1')).toBeNull();
    expect(localStorage.getItem('ra.hold.reservation-1')).toBeNull();
  });

  it('mounts the Mercado Pago Card Payment Brick and sends tokenized data to the API', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response({ publicKey: 'APP_USR_test_public', currency: 'PEN', amountUnit: 'decimal', provider: 'MercadoPago' }))
      .mockResolvedValueOnce(response({ paymentId: 'payment-2', status: 'Approved' }));
    const brickController = { unmount: jest.fn(), getFormData: jest.fn().mockResolvedValue({ token: 'tok_test_123', payment_method_id: 'visa', installments: 1, payer: { email: 'ana@example.test', identification: { type: 'DNI', number: '12345678' } } }) };
    jest.mocked(mountMercadoPagoCardPayment).mockImplementation(async (_key, settings) => {
      settings.callbacks.onReady?.();
      return brickController;
    });
    renderPage();
    await waitFor(() => expect(mountMercadoPagoCardPayment).toHaveBeenCalled());
    expect(mountMercadoPagoCardPayment).toHaveBeenCalledWith('APP_USR_test_public', expect.objectContaining({
      initialization: { amount: 10, payer: { email: 'ana@example.test' } },
      customization: expect.objectContaining({ paymentMethods: { maxInstallments: 1 } }),
    }), 'mercadopago-card-form');
    fireEvent.click(await screen.findByRole('button', { name: 'Pagar S/ 10.00' }));
    expect(await screen.findByRole('heading', { name: /Listo, .*Tu viaje está confirmado/ })).toBeInTheDocument();
    expect(JSON.parse(fetchMock.mock.calls[1][1].body as string)).toEqual({ clientRequestId: 'request-123', token: 'tok_test_123', paymentMethodId: 'visa', installments: 1, identificationType: 'DNI', identificationNumber: '12345678' });
    expect(new Headers(fetchMock.mock.calls[1][1].headers).get('Authorization')).toBe('Bearer passenger-token');
  });

  it('retries a rejected payment with a fresh request id and a new Brick token', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response({ publicKey: 'APP_USR_test_public', currency: 'PEN', amountUnit: 'decimal', provider: 'MercadoPago' }))
      .mockResolvedValueOnce(response({ paymentId: 'payment-rejected', status: 'Rejected', userMessage: 'Tarjeta rechazada' }))
      .mockResolvedValueOnce(response({ paymentId: 'payment-approved', status: 'Approved' }))
      .mockResolvedValueOnce(response([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, tickets: [{ reservationSeatId: 'seat-res-1', seatNumber: 3, floor: 1, ticketCode: 'RA-T000124', status: 'Confirmed' }] }]))
      .mockResolvedValueOnce(response(null));
    const requestIds = ['request-rejected', 'request-retry'];
    Object.defineProperty(globalThis, 'crypto', { configurable: true, value: { randomUUID: () => requestIds.shift() } });
    const brickController = { unmount: jest.fn(), getFormData: jest.fn().mockResolvedValueOnce({ token: 'tok_rejected', payment_method_id: 'visa', installments: 1 }).mockResolvedValueOnce({ token: 'tok_approved', payment_method_id: 'visa', installments: 1 }) };
    jest.mocked(mountMercadoPagoCardPayment).mockImplementation(async (_key, settings) => { settings.callbacks.onReady?.(); return brickController; });
    renderPage();
    await waitFor(() => expect(mountMercadoPagoCardPayment).toHaveBeenCalled());
    fireEvent.click(await screen.findByRole('button', { name: 'Pagar S/ 10.00' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Tarjeta rechazada');
    fireEvent.click(screen.getByRole('button', { name: 'Pagar S/ 10.00' }));
    expect(await screen.findByRole('heading', { name: /Listo, .*Tu viaje está confirmado/ })).toBeInTheDocument();
    expect(brickController.getFormData).toHaveBeenCalledTimes(2);
    expect(JSON.parse(fetchMock.mock.calls[1][1].body as string)).toMatchObject({ clientRequestId: 'request-rejected', token: 'tok_rejected' });
    expect(JSON.parse(fetchMock.mock.calls[2][1].body as string)).toMatchObject({ clientRequestId: 'request-retry', token: 'tok_approved' });
  });

  it('shows a confirmation dialog while Mercado Pago reports a pending result', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response({ publicKey: 'APP_USR_test_public', currency: 'PEN', amountUnit: 'decimal', provider: 'MercadoPago' }))
      .mockResolvedValueOnce(response({ paymentId: 'payment-pending', status: 'Pending', userMessage: 'Confirmando tu pago…' }));
    jest.mocked(mountMercadoPagoCardPayment).mockImplementation(async (_key, settings) => {
      settings.callbacks.onReady?.();
      return { unmount: jest.fn(), getFormData: jest.fn().mockResolvedValue({ token: 'tok_pending', payment_method_id: 'visa', installments: 1 }) };
    });
    renderPage();
    await waitFor(() => expect(mountMercadoPagoCardPayment).toHaveBeenCalled());
    fireEvent.click(await screen.findByRole('button', { name: 'Pagar S/ 10.00' }));
    expect(await screen.findByRole('dialog')).toHaveTextContent('No cierres esta ventana mientras Mercado Pago confirma la operación.');
    fireEvent.click(screen.getByRole('button', { name: 'Entendido' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('restores payment after a direct reload using only the authenticated reservation summary', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: '2099-12-01T10:10:00Z', departureAtUtc: state.trip.departureAtUtc, arrivalAtUtc: state.trip.arrivalAtUtc, origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', price: 10, contactEmail: 'ana@example.test', tickets: [{ reservationSeatId: 'seat-res-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held', firstNames: 'Ana', lastNames: 'Quispe', documentType: 'Dni', documentNumber: '12345678' }] }]))
      .mockResolvedValueOnce(response({ publicKey: '', currency: 'PEN', amountUnit: 'decimal', provider: 'Fake' }));
    render(<MemoryRouter initialEntries={['/pasajero/reservas/reservation-1/pago']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pago" element={<PaymentPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Pago' })).toBeInTheDocument();
    expect(screen.getByText('AYC')).toBeInTheDocument();
    expect(screen.getByText('HUA')).toBeInTheDocument();
    expect(screen.getByText('Ana Quispe')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Pagar S/ 10.00' })).toBeEnabled());
  });

  it('restores the saved trip context and price when payment reloads without navigation state', async () => {
    sessionStorage.setItem('ra.hold.reservation-1', 'restored-hold-token');
    saveTripContext(state.trip, state.search);
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: '2099-12-01T10:10:00Z', tickets: [{ reservationSeatId: 'seat-res-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held', firstNames: 'Ana', lastNames: 'Quispe' }] }]))
      .mockResolvedValueOnce(response({ publicKey: '', currency: 'PEN', amountUnit: 'decimal', provider: 'Fake' }));
    render(<MemoryRouter initialEntries={['/pasajero/reservas/reservation-1/pago']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pago" element={<PaymentPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Pago' })).toBeInTheDocument();
    expect(screen.getByText('AYC')).toBeInTheDocument();
    expect(screen.getByText('HUA')).toBeInTheDocument();
    expect(screen.getByText('Paga S/ 10.00 con tarjeta de crédito o débito.')).toBeInTheDocument();
  });

  it('shows the issued ticket and only the PDF and trips actions after confirmation', async () => {
    saveTripContext(state.trip, state.search);
    saveTripContext({ ...state.trip, tripId: 'trip-2' }, state.search);
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, tickets: [{ reservationSeatId: 'seat-res-1', seatNumber: 3, floor: 1, ticketCode: 'RA-T000123', status: 'Confirmed' }] }])).mockResolvedValueOnce(response(null));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/emitido', state }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger', fullName: 'Ana Quispe' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /><Route path="/pasajero/pasajes" element={<h1>Mis viajes</h1>} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText('RA-T000123')).toBeInTheDocument();
    expect(await screen.findByRole('img', { name: 'Código QR RA-T000123' })).toHaveAttribute('src', expect.stringContaining('data:image/svg+xml'));
    expect(screen.getByText('••••5678')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Descargar pasajes' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ir a mis viajes' })).toBeInTheDocument();
    expect(screen.queryByText(/WhatsApp|calendario|Nueva venta/i)).not.toBeInTheDocument();
    await waitFor(() => expect(getTripContext('trip-1')).toBeNull());
    expect(getTripContext('trip-2')).not.toBeNull();
  });
  it('groups issued tickets by passenger with one download button and one PDF per passenger', async () => {
    const reservation = { reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, tickets: [
      { reservationSeatId: 'rs-4', seatNumber: 4, floor: 1, ticketCode: 'RA-T4', status: 'Confirmed', passengerKey: 'k1', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' },
      { reservationSeatId: 'rs-2', seatNumber: 2, floor: 1, ticketCode: 'RA-T2', status: 'Confirmed', passengerKey: 'k2', documentNumber: '87654321', firstNames: 'Luis', lastNames: 'Rojas' },
      { reservationSeatId: 'rs-1', seatNumber: 1, floor: 1, ticketCode: 'RA-T1', status: 'Confirmed', passengerKey: 'k1', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' },
      { reservationSeatId: 'rs-3', seatNumber: 3, floor: 1, ticketCode: 'RA-T3', status: 'Confirmed', passengerKey: 'k1', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' },
    ] };
    const pdfUrls: string[] = [];
    (global.fetch as jest.Mock).mockImplementation(async (input: string) => {
      if (input.endsWith('/me/reservations')) return response([reservation]);
      if (input.includes('tickets.pdf')) { pdfUrls.push(input); return { ok: true, status: 200, headers: new Headers({ 'Content-Disposition': 'attachment; filename="RA-V1.pdf"' }), blob: async () => new Blob(['%PDF']) }; }
      return response(null);
    });
    Object.assign(URL, { createObjectURL: jest.fn(() => 'blob:pdf'), revokeObjectURL: jest.fn() });
    const click = jest.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/emitido', state: { trip: state.trip, search: state.search } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger', fullName: 'Ana Quispe' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Ana Quispe · Asientos 1, 3 y 4' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Luis Rojas · Asiento 2' })).toBeInTheDocument();
    expect(screen.getAllByRole('article')).toHaveLength(2);
    expect(screen.getAllByText('••••5678')).toHaveLength(1);
    expect(screen.getByRole('group', { name: 'Asiento 3' })).toHaveTextContent('RA-T3');
    expect(screen.queryByText(/Piso/)).not.toBeInTheDocument();
    expect(screen.getAllByRole('button')).toHaveLength(1);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    await waitFor(() => expect(pdfUrls).toHaveLength(2), { timeout: 3000 });
    expect(pdfUrls).toEqual(['/api/v1/me/reservations/reservation-1/tickets.pdf?passenger=k1', '/api/v1/me/reservations/reservation-1/tickets.pdf?passenger=k2']);
    expect(click).toHaveBeenCalledTimes(2);
    click.mockRestore();
  });

  it('shows the floor on issued tickets only when the vehicle has two floors', async () => {
    const reservation = { reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, tickets: [
      { reservationSeatId: 'rs-1', seatNumber: 1, floor: 1, ticketCode: 'RA-T1', status: 'Confirmed', passengerKey: 'k1', firstNames: 'Ana', lastNames: 'Quispe' },
      { reservationSeatId: 'rs-9', seatNumber: 9, floor: 2, ticketCode: 'RA-T9', status: 'Confirmed', passengerKey: 'k1', firstNames: 'Ana', lastNames: 'Quispe' },
    ] };
    (global.fetch as jest.Mock).mockImplementation(async (input: string) => input.endsWith('/me/reservations') ? response([reservation]) : response(null));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/emitido', state: { trip: state.trip, search: state.search } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger', fullName: 'Ana Quispe' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Ana Quispe · Asientos 1 y 9' })).toBeInTheDocument();
    expect(screen.getByText('Piso 1')).toBeInTheDocument();
    expect(screen.getByText('Piso 2')).toBeInTheDocument();
  });

  it('no muestra textos técnicos en inglés al preparar el pago ni al emitir el pasaje', async () => {
    sessionStorage.setItem('ra.hold.reservation-1', 'opaque-token');
    (global.fetch as jest.Mock).mockResolvedValueOnce(response({ title: 'Internal Server Error', detail: 'The request failed: invalid configuration.' }, 500));
    const payment = renderPage();
    expect(await screen.findByText('No pudimos preparar el pago seguro. Inténtalo de nuevo.')).toBeInTheDocument();
    expect(screen.queryByText(/invalid configuration/)).not.toBeInTheDocument();
    payment.unmount();

    (global.fetch as jest.Mock).mockReset().mockResolvedValue(response({ title: 'Internal Server Error', detail: 'The reservation was not found.' }, 500));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/emitido', state }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos cargar tus pasajes. Inténtalo de nuevo.');
  });
});
