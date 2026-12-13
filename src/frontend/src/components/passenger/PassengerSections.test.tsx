import { fireEvent, render, screen, within } from '@testing-library/react';
import { EmptyState } from '@/components/passenger/EmptyState';
import { ErrorState } from '@/components/passenger/ErrorState';
import { HowItWorks } from '@/components/passenger/HowItWorks';
import { PopularRouteCard } from '@/components/passenger/PopularRouteCard';
import { TrustStrip } from '@/components/passenger/TrustStrip';

const image = { src: 'ruta.jpg', width: 960, height: 1440 };
const route = { origin: 'Ayacucho', destination: 'Cangallo', detail: 'Salidas diarias' } as const;

describe('PopularRouteCard', () => {
  it.each([true, false])('muestra la ruta, el detalle y la imagen perezosa con dimensiones (destacada: %s)', featured => {
    const onSelect = jest.fn();
    render(<PopularRouteCard route={route} image={image} featured={featured} onSelect={onSelect} />);
    const button = screen.getByRole('button', { name: /Ayacucho\s+a\s+Cangallo/ });
    expect(within(button).getByText('Salidas diarias')).toBeInTheDocument();
    const img = within(button).getByRole('img');
    expect(img).toHaveAttribute('loading', 'lazy');
    expect(img).toHaveAttribute('width', '960');
    expect(img).toHaveAttribute('height', '1440');
    expect(img.getAttribute('alt')).not.toMatch(/lima/i);
    fireEvent.click(button);
    expect(onSelect).toHaveBeenCalledWith(route);
  });
});

describe('HowItWorks', () => {
  it('explica la compra en cuatro pasos ordenados, con la retención de 10 minutos', () => {
    render(<HowItWorks />);
    expect(screen.getByRole('heading', { level: 2, name: 'Cómo comprar tu pasaje' })).toBeInTheDocument();
    const steps = screen.getAllByRole('listitem');
    expect(steps).toHaveLength(4);
    expect(steps[0]).toHaveTextContent('Busca tu viaje');
    expect(steps[1]).toHaveTextContent('10 minutos');
    expect(steps[2]).toHaveTextContent('Mercado Pago');
    expect(steps[3]).toHaveTextContent('código QR');
  });
});

describe('TrustStrip', () => {
  it('resume retención, pago seguro, pasaje digital y empresas de Ayacucho', () => {
    render(<TrustStrip />);
    const items = within(screen.getByRole('region', { name: 'Por qué comprar en RutaAndina' })).getAllByRole('listitem');
    expect(items).toHaveLength(4);
    expect(screen.getByText('Asiento retenido 10 minutos')).toBeInTheDocument();
    expect(screen.getByText('Pago seguro con tarjeta')).toBeInTheDocument();
    expect(screen.getByText('Pasaje digital con QR')).toBeInTheDocument();
    expect(screen.getByText('Empresas de Ayacucho')).toBeInTheDocument();
  });
});

describe('EmptyState', () => {
  it('muestra título, descripción y la acción para seguir', () => {
    render(<EmptyState title="Sin salidas" description="Prueba con otra fecha." action={<button type="button">Cambiar fecha</button>} />);
    expect(screen.getByRole('heading', { name: 'Sin salidas' })).toBeInTheDocument();
    expect(screen.getByText('Prueba con otra fecha.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Cambiar fecha' })).toBeInTheDocument();
  });

  it('funciona sin descripción ni acción', () => {
    render(<EmptyState title="Nada por aquí" />);
    expect(screen.getByRole('heading', { name: 'Nada por aquí' })).toBeInTheDocument();
  });
});

describe('ErrorState', () => {
  it('anuncia el error y permite reintentar', () => {
    const onRetry = jest.fn();
    render(<ErrorState title="No pudimos buscar" message="Revisa tu conexión." onRetry={onRetry} />);
    expect(screen.getByRole('alert')).toHaveTextContent('No pudimos buscar');
    expect(screen.getByRole('alert')).toHaveTextContent('Revisa tu conexión.');
    fireEvent.click(screen.getByRole('button', { name: 'Intentar de nuevo' }));
    expect(onRetry).toHaveBeenCalledTimes(1);
  });

  it('acepta una etiqueta propia y una acción adicional, o ninguna', () => {
    const { rerender } = render(<ErrorState title="Error" onRetry={() => undefined} retryLabel="Reintentar" action={<a href="/pasajero">Volver</a>} />);
    expect(screen.getByRole('button', { name: 'Reintentar' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Volver' })).toBeInTheDocument();
    rerender(<ErrorState title="Solo aviso" />);
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });
});
