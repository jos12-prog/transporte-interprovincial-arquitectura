import { formatVehicleName } from './vehicleName';

describe('formatVehicleName', () => {
  it('does not duplicate a model matching the visible name', () => {
    expect(formatVehicleName(' Avanza ', ' avanza ')).toBe('Avanza');
  });
  it('shows the model when names differ', () => {
    expect(formatVehicleName('Toyota Avanza', 'Avanza')).toBe('Toyota Avanza · Avanza');
    expect(formatVehicleName('Unidad 12', 'Avanza')).toBe('Unidad 12 · Avanza');
  });
});
