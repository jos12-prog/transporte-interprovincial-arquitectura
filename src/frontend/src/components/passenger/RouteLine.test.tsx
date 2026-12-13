import { render, screen } from '@testing-library/react';
import { CITIES } from '@/lib/passengerCatalog';
import { RouteLine, RouteMap } from '@/components/passenger/RouteLine';

describe('RouteLine', () => {
  it('muestra la duración entre las dos paradas', () => {
    render(<RouteLine label="3 h 10 min" />);
    expect(screen.getByText('3 h 10 min')).toBeInTheDocument();
  });

  it('funciona sin etiqueta', () => {
    const { container } = render(<RouteLine />);
    expect(container.textContent).toBe('');
  });
});

describe('RouteMap', () => {
  it('describe el mapa y nombra Huamanga y todas las provincias sin Lima', () => {
    render(<RouteMap />);
    const map = screen.getByRole('img', { name: /Huamanga y las provincias de Ayacucho/ });
    expect(map).toBeInTheDocument();
    expect(screen.getByText('Huamanga')).toBeInTheDocument();
    CITIES.filter(city => city !== 'Ayacucho').forEach(city => expect(screen.getByText(city)).toBeInTheDocument());
    expect(map.textContent).not.toMatch(/lima/i);
  });

  it('resalta con acento solo las rutas de la selección', () => {
    const { container } = render(<RouteMap origin="Ayacucho" destination="Cangallo" animate={false} />);
    expect(container.querySelectorAll('path.stroke-accent-500')).toHaveLength(1);
    expect(container.querySelectorAll('path')).toHaveLength(CITIES.length - 1);
  });
});
