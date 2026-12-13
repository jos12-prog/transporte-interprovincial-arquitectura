import { fireEvent, render, screen, within } from '@testing-library/react';
import { limaToday } from '@/api/trips';
import { SearchForm, addDays } from '@/components/passenger/SearchForm';

function setup(props: Partial<React.ComponentProps<typeof SearchForm>> = {}) {
  const onSubmit = jest.fn();
  render(<SearchForm onSubmit={onSubmit} {...props} />);
  return { onSubmit };
}

describe('SearchForm', () => {
  it('parte con Ayacucho a Huanta y la fecha de hoy, y envía esos valores', () => {
    const { onSubmit } = setup();
    expect(screen.getByRole('combobox', { name: 'Origen' })).toHaveValue('Ayacucho');
    expect(screen.getByRole('combobox', { name: 'Destino' })).toHaveValue('Huanta');
    expect(screen.getByLabelText('Fecha de viaje')).toHaveValue(limaToday());
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(onSubmit).toHaveBeenCalledWith({ origin: 'Ayacucho', destination: 'Huanta', date: limaToday() });
  });

  it('usa el mismo listado de ciudades para origen y destino, sin Lima', () => {
    setup();
    const names = (label: string) => within(screen.getByRole('combobox', { name: label })).getAllByRole('option').map(option => option.textContent);
    expect(names('Origen')).toEqual(names('Destino'));
    expect(names('Origen')).toHaveLength(9);
    expect(names('Origen')).not.toContain('Lima');
    expect(names('Destino')).not.toContain('Lima');
  });

  it('permite elegir Hoy y Mañana con atajos', () => {
    const { onSubmit } = setup();
    const tomorrow = addDays(limaToday(), 1);
    const todayButton = screen.getByRole('button', { name: 'Hoy' });
    const tomorrowButton = screen.getByRole('button', { name: 'Mañana' });
    expect(todayButton).toHaveAttribute('aria-pressed', 'true');
    fireEvent.click(tomorrowButton);
    expect(screen.getByLabelText('Fecha de viaje')).toHaveValue(tomorrow);
    expect(tomorrowButton).toHaveAttribute('aria-pressed', 'true');
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ date: tomorrow }));
    fireEvent.click(todayButton);
    expect(screen.getByLabelText('Fecha de viaje')).toHaveValue(limaToday());
  });

  it('no envía cuando origen y destino son iguales y explica el motivo', () => {
    const { onSubmit } = setup();
    fireEvent.change(screen.getByRole('combobox', { name: 'Destino' }), { target: { value: 'Ayacucho' } });
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(onSubmit).not.toHaveBeenCalled();
    expect(screen.getByRole('alert')).toHaveTextContent('El origen y el destino deben ser distintos.');
    expect(screen.getByRole('combobox', { name: 'Origen' })).toBeInvalid();
    fireEvent.change(screen.getByRole('combobox', { name: 'Destino' }), { target: { value: 'Cangallo' } });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('intercambia Ayacucho y Huanta y envía Huanta a Ayacucho', () => {
    const { onSubmit } = setup();
    fireEvent.click(screen.getByRole('button', { name: 'Intercambiar origen y destino' }));
    expect(screen.getByRole('combobox', { name: 'Origen' })).toHaveValue('Huanta');
    expect(screen.getByRole('combobox', { name: 'Destino' })).toHaveValue('Ayacucho');
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(onSubmit).toHaveBeenCalledWith({ origin: 'Huanta', destination: 'Ayacucho', date: limaToday() });
  });

  it('acepta valores iniciales, texto de acción propio y avisa los cambios', () => {
    const onChange = jest.fn();
    setup({ initialOrigin: 'Huanta', initialDestination: 'Ayacucho', initialDate: '2030-01-05', variant: 'compact', submitLabel: 'Actualizar búsqueda', onChange });
    expect(screen.getByRole('button', { name: 'Actualizar búsqueda' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Hoy' })).not.toBeInTheDocument();
    expect(onChange).toHaveBeenLastCalledWith({ origin: 'Huanta', destination: 'Ayacucho', date: '2030-01-05' });
    fireEvent.change(screen.getByRole('combobox', { name: 'Destino' }), { target: { value: 'Puquio' } });
    expect(onChange).toHaveBeenLastCalledWith({ origin: 'Huanta', destination: 'Puquio', date: '2030-01-05' });
  });

  it('suma días a una fecha cruzando el fin de mes', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
  });
});
