import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerDetailsPage } from '@/pages/PassengerCheckoutPages';

const state = {
  hold: { reservationId: 'reservation-1', holdToken: 'opaque-hold-token', expiresAtUtc: '2099-12-01T10:10:00Z', seatNumbers: [3] },
  trip: { tripId: 'trip-1', companyId: 'company-1', companyName: 'Andes Express', agencyId: 'agency-1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 },
  search: '?origin=Ayacucho',
};
const held = [{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: state.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }];

const api = (body: unknown, status = 200) => ({ ok: status >= 200 && status < 300, status, json: async () => body });
const fetchMock = () => global.fetch as jest.Mock;

function renderForm() {
  return render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pasajeros', state }]}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes>
    <Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} />
    <Route path="/pasajero/reservas/:reservationId/pago" element={<h1>Pago seguro</h1>} />
  </Routes></AuthProvider></MemoryRouter>);
}

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
function fillValid() {
  type('Número de documento', '12345678');
  type('Nombres', 'Ana');
  type('Apellidos', 'Quispe');
  type('Celular (+51)', '999111222');
  type('Correo', 'ana@example.test');
}
async function ready() {
  renderForm();
  await waitFor(() => expect(screen.getByRole('button', { name: 'Ir a pagar' })).toBeEnabled());
}

describe('validación del formulario de pasajeros', () => {
  const scrollIntoView = jest.fn();
  beforeEach(() => {
    sessionStorage.clear();
    scrollIntoView.mockClear();
    Element.prototype.scrollIntoView = scrollIntoView;
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValueOnce(api(held)) });
  });
  afterEach(() => jest.restoreAllMocks());

  it('DNI: solo números, 8 como máximo, y mensaje accesible al salir del campo', async () => {
    await ready();
    const dni = screen.getByLabelText('Número de documento');
    expect(dni).toHaveAttribute('maxlength', '8');
    expect(dni).toHaveAttribute('inputmode', 'numeric');
    expect(dni).toHaveAttribute('pattern', '[0-9]*');
    type('Número de documento', '12ab-3');
    expect(dni).toHaveValue('123');
    expect(dni).not.toHaveAttribute('aria-invalid');
    fireEvent.blur(dni);
    const message = screen.getByText('El DNI debe tener 8 dígitos.');
    expect(dni).toHaveAttribute('aria-invalid', 'true');
    expect(dni).toHaveAttribute('aria-describedby', message.id);
    expect(dni).toHaveClass('border-danger-600');
    type('Número de documento', '12345678');
    expect(screen.queryByText('El DNI debe tener 8 dígitos.')).not.toBeInTheDocument();
    expect(dni).not.toHaveAttribute('aria-invalid');
    expect(dni).not.toHaveClass('border-danger-600');
  });

  it('carné de extranjería y pasaporte: obligatorio, sin espacios y hasta 32 caracteres', async () => {
    await ready();
    fireEvent.change(screen.getByLabelText('Tipo de documento'), { target: { value: 'Ce' } });
    const document = screen.getByLabelText('Número de documento');
    expect(document).toHaveAttribute('maxlength', '32');
    expect(document).not.toHaveAttribute('pattern');
    fireEvent.blur(document);
    expect(screen.getByText('Ingresa el número de documento.')).toBeInTheDocument();
    type('Número de documento', 'AB 123');
    expect(screen.getByText('El número de documento no es válido: usa hasta 32 caracteres sin espacios.')).toBeInTheDocument();
    type('Número de documento', 'AB123456');
    expect(screen.queryByText(/El número de documento no es válido/)).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Tipo de documento'), { target: { value: 'Dni' } });
    expect(screen.getByLabelText('Número de documento')).toHaveValue('123456');
  });

  it('nombres y apellidos obligatorios', async () => {
    await ready();
    fireEvent.blur(screen.getByLabelText('Nombres'));
    fireEvent.blur(screen.getByLabelText('Apellidos'));
    expect(screen.getByText('Ingresa los nombres del pasajero.')).toBeInTheDocument();
    expect(screen.getByText('Ingresa los apellidos del pasajero.')).toBeInTheDocument();
    type('Nombres', '   ');
    expect(screen.getByText('Ingresa los nombres del pasajero.')).toBeInTheDocument();
    type('Nombres', 'Ana');
    expect(screen.queryByText('Ingresa los nombres del pasajero.')).not.toBeInTheDocument();
  });

  it('celular: 9 dígitos que empieza en 9, teclado telefónico y solo números', async () => {
    await ready();
    const phone = screen.getByLabelText('Celular (+51)');
    expect(phone).toHaveAttribute('maxlength', '9');
    expect(phone).toHaveAttribute('inputmode', 'tel');
    type('Celular (+51)', '8a1-23');
    expect(phone).toHaveValue('8123');
    fireEvent.blur(phone);
    expect(screen.getByText('El celular debe tener 9 dígitos y empezar con 9.')).toBeInTheDocument();
    expect(phone).toHaveAttribute('aria-invalid', 'true');
    expect(phone).toHaveAttribute('aria-describedby', 'contactPhone-error');
    type('Celular (+51)', '999111222');
    expect(screen.queryByText('El celular debe tener 9 dígitos y empezar con 9.')).not.toBeInTheDocument();
  });

  it('correo con formato válido (no solo type=email)', async () => {
    await ready();
    const email = screen.getByLabelText('Correo');
    type('Correo', 'ana@example');
    fireEvent.blur(email);
    expect(screen.getByText('Ingresa un correo válido.')).toBeInTheDocument();
    expect(email).toHaveAttribute('aria-invalid', 'true');
    type('Correo', 'ana@example.test');
    expect(screen.queryByText('Ingresa un correo válido.')).not.toBeInTheDocument();
  });

  it('no envía con errores, muestra todos los mensajes y enfoca el primer campo inválido', async () => {
    await ready();
    type('Número de documento', '12345678');
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    await waitFor(() => expect(screen.getByText('Ingresa los nombres del pasajero.')).toBeInTheDocument());
    expect(screen.getByText('Ingresa los apellidos del pasajero.')).toBeInTheDocument();
    expect(screen.getByText('El celular debe tener 9 dígitos y empezar con 9.')).toBeInTheDocument();
    expect(screen.getByText('Ingresa un correo válido.')).toBeInTheDocument();
    const first = screen.getByLabelText('Nombres');
    expect(document.activeElement).toBe(first);
    expect(scrollIntoView).toHaveBeenCalledWith({ block: 'center' });
    expect(scrollIntoView.mock.contexts[0]).toBe(first);
    expect(fetchMock()).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole('heading', { name: 'Pago seguro' })).not.toBeInTheDocument();
  });

  it('con todo válido envía los datos y avanza al pago', async () => {
    fetchMock().mockResolvedValueOnce(api(null, 204));
    await ready();
    fillValid();
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    expect(await screen.findByRole('heading', { name: 'Pago seguro' })).toBeInTheDocument();
    expect(fetchMock()).toHaveBeenCalledTimes(2);
  });

  it('ante un 400 con detalle técnico en inglés muestra un aviso en español junto al formulario y hace scroll', async () => {
    fetchMock().mockResolvedValueOnce(api({ title: 'Bad Request', detail: "The document number is invalid. (Parameter 'documentNumber')" }, 400));
    await ready();
    fillValid();
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Revisa los datos de los pasajeros e inténtalo de nuevo.');
    expect(screen.queryByText(/Parameter|document number is invalid/)).not.toBeInTheDocument();
    expect(alert.closest('form')).not.toBeNull();
    expect(scrollIntoView.mock.contexts).toContain(alert);
    expect(scrollIntoView).toHaveBeenLastCalledWith({ block: 'center' });
  });

  it('ante un 400 con detalle en español lo muestra tal cual', async () => {
    fetchMock().mockResolvedValueOnce(api({ title: 'Solicitud no válida', detail: 'El DNI debe tener 8 dígitos.' }, 400));
    await ready();
    fillValid();
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('El DNI debe tener 8 dígitos.');
  });

  it('otros errores del servidor conservan el aviso general de la página', async () => {
    fetchMock().mockResolvedValueOnce(api({ detail: 'No pudimos guardar los datos ahora.' }, 500));
    await ready();
    fillValid();
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    expect(await screen.findByText('No pudimos guardar los datos ahora.')).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('No pudimos guardar los datos ahora.');
  });
});
