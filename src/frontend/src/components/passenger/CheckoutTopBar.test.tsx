import { render, screen } from '@testing-library/react';
import { CheckoutTopBar } from '@/components/passenger/CheckoutTopBar';

describe('CheckoutTopBar', () => {
  it('muestra «Volver» y el texto compacto «Paso X de 4»', () => {
    render(<CheckoutTopBar step={2} back={<a href="/atras">Cambiar asientos</a>} />);
    expect(screen.getByRole('link', { name: 'Cambiar asientos' })).toBeInTheDocument();
    expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Pasos de compra' })).toBeInTheDocument();
  });

  it('marca el paso actual en el stepper de pantallas medianas', () => {
    render(<CheckoutTopBar step={3} back={<a href="/atras">Volver</a>} />);
    expect(screen.getAllByRole('listitem')).toHaveLength(4);
    expect(screen.getByRole('listitem', { current: 'step' })).toHaveTextContent('Pago');
  });

  it('en el paso 4 marca los 4 pasos como completos y muestra «Compra completa» en celular', () => {
    render(<CheckoutTopBar step={4} back={<a href="/pasajero/pasajes">Ir a mis viajes</a>} />);
    expect(screen.getByText('Compra completa')).toBeInTheDocument();
    expect(screen.queryByText('Paso 4 de 4')).not.toBeInTheDocument();
    expect(screen.queryByRole('listitem', { current: 'step' })).not.toBeInTheDocument();
    screen.getAllByRole('listitem').forEach(item => expect(item.querySelector('svg')).not.toBeNull());
  });

  it('queda fija bajo el encabezado y por debajo de él', () => {
    const { container } = render(<CheckoutTopBar step={1} back={<a href="/atras">Volver</a>} />);
    expect(container.firstChild).toHaveClass('fixed', 'inset-x-0', 'top-16', 'z-20', 'bg-white');
  });

  it('oculta la barra para tecnologías de asistencia y foco cuando no es visible', () => {
    const { container } = render(<CheckoutTopBar step={2} visible={false} back={<a href="/atras">Volver</a>} />);
    expect(container.firstChild).toHaveAttribute('aria-hidden', 'true');
    expect(container.firstChild).toHaveAttribute('inert');
    expect(container.firstChild).toHaveClass('opacity-0', 'invisible');
    expect(screen.queryByRole('link', { name: 'Volver' })).not.toBeInTheDocument();
  });
});
