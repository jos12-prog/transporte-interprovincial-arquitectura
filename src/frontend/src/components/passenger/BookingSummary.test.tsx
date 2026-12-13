import { fireEvent, render, screen, within } from '@testing-library/react';
import { BookingSummary } from '@/components/passenger/BookingSummary';
import type { TripSearchResult } from '@/api/trips';

const trip: TripSearchResult = { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:30:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 };

const base = {
  trip,
  lines: [{ key: '3', label: 'Asiento 3', value: 'S/ 10.00' }, { key: '4', label: 'Asiento 4', value: 'S/ 10.00' }],
  barTitle: '2 asientos seleccionados',
  total: 'S/ 20.00',
  action: { label: 'Continuar' },
};

describe('BookingSummary', () => {
  it('resume el viaje con la línea de ruta, los asientos y el total', () => {
    render(<BookingSummary {...base} />);
    const summary = screen.getByRole('complementary', { name: 'Resumen de la compra' });
    expect(within(summary).getByRole('heading', { name: 'Tu viaje' })).toBeInTheDocument();
    expect(within(summary).getByText('Ayacucho → Huanta')).toBeInTheDocument();
    expect(within(summary).getByText('mar 01 dic · 05:00')).toBeInTheDocument();
    expect(within(summary).getByText('05:00')).toBeInTheDocument();
    expect(within(summary).getByText('06:30')).toBeInTheDocument();
    expect(within(summary).getByText('1 h 30 min')).toBeInTheDocument();
    expect(within(summary).getByText('AYC')).toBeInTheDocument();
    expect(within(summary).getByText('HUA')).toBeInTheDocument();
    expect(within(summary).getByRole('list', { name: 'Detalle de asientos' }).children).toHaveLength(2);
    expect(within(summary).getByText('S/ 20.00')).toBeInTheDocument();
    expect(summary.textContent).not.toMatch(/lima/i);
  });

  it('acepta un título propio y un texto de apoyo', () => {
    render(<BookingSummary {...base} title="Resumen de compra" note="Retenidos 10 minutos" />);
    expect(screen.getByRole('heading', { name: 'Resumen de compra' })).toBeInTheDocument();
    expect(screen.getByText('Retenidos 10 minutos')).toBeInTheDocument();
  });

  it('muestra el texto vacío cuando aún no hay asientos y funciona sin datos del viaje', () => {
    render(<BookingSummary trip={null} lines={[]} emptyText="Aún no eliges asientos" barTitle="Aún no eliges asientos" total="Precio no disponible" action={{ label: 'Continuar', disabled: true }} />);
    expect(screen.getAllByText('Aún no eliges asientos')).toHaveLength(2);
    expect(screen.getByText('Precio no disponible')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continuar' })).toBeDisabled();
  });

  it('dispara la acción principal una sola vez', () => {
    const onClick = jest.fn();
    render(<BookingSummary {...base} action={{ label: 'Continuar', onClick }} />);
    expect(screen.getAllByRole('button', { name: 'Continuar' })).toHaveLength(1);
    fireEvent.click(screen.getByRole('button', { name: 'Continuar' }));
    expect(onClick).toHaveBeenCalledTimes(1);
  });

  it('muestra el estado de proceso y bloquea la acción', () => {
    const onClick = jest.fn();
    render(<BookingSummary {...base} action={{ label: 'Continuar', busy: true, busyLabel: 'Guardando…', onClick }} />);
    const button = screen.getByRole('button', { name: 'Guardando…' });
    expect(button).toBeDisabled();
    fireEvent.click(button);
    expect(onClick).not.toHaveBeenCalled();
  });

  it('puede enviar un formulario externo con el botón del resumen', () => {
    render(<BookingSummary {...base} action={{ label: 'Ir a pagar', type: 'submit', form: 'passenger-form' }} />);
    const button = screen.getByRole('button', { name: 'Ir a pagar' });
    expect(button).toHaveAttribute('type', 'submit');
    expect(button).toHaveAttribute('form', 'passenger-form');
  });

  it('en móvil despliega y pliega el detalle desde la barra inferior', () => {
    render(<BookingSummary {...base} notice={<p>Alcanzaste el máximo de 10 asientos por retención.</p>} />);
    const toggle = screen.getByRole('button', { name: '2 asientos seleccionados' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    const detail = document.getElementById(toggle.getAttribute('aria-controls')!)!;
    expect(detail).toHaveClass('hidden', 'lg:block');
    fireEvent.click(toggle);
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
    expect(detail).toHaveClass('block');
    expect(detail).not.toHaveClass('hidden');
    expect(screen.getByText('Alcanzaste el máximo de 10 asientos por retención.')).toBeInTheDocument();
  });

  it('respeta el área segura del dispositivo en la barra fija', () => {
    render(<BookingSummary {...base} />);
    expect(screen.getByRole('complementary').className).toContain('env(safe-area-inset-bottom)');
    expect(screen.getByRole('complementary')).toHaveClass('fixed', 'bottom-0', 'lg:sticky');
  });
});
