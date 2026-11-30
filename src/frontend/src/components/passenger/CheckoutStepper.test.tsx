import { render, screen } from '@testing-library/react';
import { CheckoutStepper } from '@/components/passenger/CheckoutStepper';

describe('CheckoutStepper', () => {
  it('shows all four completed stages after purchase and identifies the PDF action', () => {
    render(<CheckoutStepper step={4} heading="¡Compra completa!" stageSummaries={['Asientos 1 y 4', '2 viajeros', 'S/ 40.00 pagado', 'Descárgalo en PDF']} />);
    expect(screen.getByText(/Descárgalo en PDF/)).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Pasos de compra' })).toBeInTheDocument();
    expect(screen.getAllByRole('listitem')).toHaveLength(4);
    expect(screen.queryByRole('listitem', { current: 'step' })).not.toBeInTheDocument();
    expect(screen.getByText('¡Compra completa!')).toBeInTheDocument();
    expect(screen.getByText('2 viajeros')).toBeInTheDocument();
    expect(screen.getByText('S/ 40.00 pagado')).toBeInTheDocument();
  });

  it('shows realtime availability and completed connecting lines on seat selection', () => {
    const availability = render(<CheckoutStepper step={1} />);
    expect(screen.getByText('Disponibilidad en tiempo real')).toBeInTheDocument();
    availability.unmount();
    const { container } = render(<CheckoutStepper step={2} stageSummaries={['Asientos 1 y 4', 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} />);
    expect(screen.getByText('Asientos 1 y 4')).toBeInTheDocument();
    expect(container.querySelectorAll('li')[1]).toHaveClass('before:bg-primary-600');
  });

  it('marks only the current stage while earlier stages are complete', () => {
    render(<CheckoutStepper step={3} summary="Ayacucho → Huanta" />);
    expect(screen.getByRole('listitem', { current: 'step' })).toHaveTextContent('Pago');
    expect(screen.getByText('Ayacucho → Huanta')).toBeInTheDocument();
  });
});
