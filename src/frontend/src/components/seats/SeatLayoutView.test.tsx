import { fireEvent, render, screen } from '@testing-library/react';
import { SeatLayoutView, type SeatLayoutPosition } from '@/components/seats/SeatLayoutView';
import { SeatLegend } from '@/components/seats/SeatLegend';

const seats: SeatLayoutPosition[] = [
  { number: 1, floor: 1, row: 1, column: 2, status: 'Available' },
  { number: 2, floor: 1, row: 1, column: 3, status: 'Available' },
  { number: 3, floor: 1, row: 2, column: 2, status: 'Held' },
  { number: 4, floor: 1, row: 2, column: 3, status: 'Occupied' },
];

describe('SeatLayoutView (selección)', () => {
  it('da a cada asiento un nombre accesible con número y estado, y bloquea los no disponibles', () => {
    render(<SeatLayoutView seats={seats} mode="select" selectedNumbers={[2]} />);
    expect(screen.getByRole('button', { name: 'Asiento 1, Libre' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Asiento 2, Seleccionado' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Asiento 3, Retenido · otra persona lo está pagando' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Asiento 4, Ocupado' })).toBeDisabled();
  });

  it('anima solo el asiento seleccionado y distingue los estados sin depender del color', () => {
    render(<SeatLayoutView seats={seats} mode="select" selectedNumbers={[2]} />);
    expect(screen.getByRole('button', { name: 'Asiento 2, Seleccionado' })).toHaveClass('motion-safe:animate-seat-pop');
    expect(screen.getByRole('button', { name: 'Asiento 1, Libre' })).not.toHaveClass('motion-safe:animate-seat-pop');
    expect(screen.getByRole('button', { name: 'Asiento 2, Seleccionado' }).querySelector('svg.lucide-check')).not.toBeNull();
    expect(screen.getByRole('button', { name: 'Asiento 3, Retenido · otra persona lo está pagando' }).querySelector('svg.lucide-clock3')).not.toBeNull();
    expect(screen.getByRole('button', { name: 'Asiento 4, Ocupado' })).toHaveClass('line-through');
    expect(screen.getByRole('button', { name: 'Asiento 4, Ocupado' }).className).toContain('repeating-linear-gradient');
  });

  it('mantiene objetivos táctiles de 44 px en móvil y notifica la selección', () => {
    const onSeatToggle = jest.fn();
    render(<SeatLayoutView seats={seats} mode="select" onSeatToggle={onSeatToggle} />);
    const seat = screen.getByRole('button', { name: 'Asiento 1, Libre' });
    expect(seat).toHaveClass('h-11', 'w-11');
    fireEvent.click(seat);
    expect(onSeatToggle).toHaveBeenCalledWith(1);
  });

  it('rotula el frente del vehículo sin mayúsculas forzadas', () => {
    render(<SeatLayoutView seats={seats} mode="select" />);
    expect(screen.getByText('▲ Frente')).toBeInTheDocument();
  });
});

describe('SeatLegend', () => {
  it('explica los cuatro estados del plano', () => {
    render(<SeatLegend />);
    const list = screen.getByRole('list', { name: 'Leyenda de asientos' });
    expect(list.children).toHaveLength(4);
    ['Libre', 'Tu selección', 'Retenido', 'Ocupado'].forEach(name => expect(screen.getByText(name)).toBeInTheDocument());
    expect(screen.getByText('Tócalo para elegirlo')).toBeInTheDocument();
    expect(screen.getByText('Ya pagado, no disponible')).toBeInTheDocument();
  });
});
