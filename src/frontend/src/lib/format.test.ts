import { formatLimaDate, formatLimaDateTile, formatLimaTime, formatLimaTripDateTime, limaDateKey, formatTripDuration } from './format';

describe('Lima date formatting', () => {
  it('formats trip departure in Spanish without seconds in America/Lima', () => {
    expect(formatLimaTripDateTime('2026-11-25T13:00:00Z')).toBe('mié 25 nov · 08:00');
  });

  it('formats fare dates as day, abbreviated month, and year', () => {
    expect(formatLimaDate('2026-10-26')).toBe('26 oct 2026');
  });

  it('formats the Mis viajes date tile in Lima time', () => {
    expect(formatLimaDateTile('2026-11-21T13:00:00Z')).toEqual({ month: 'NOV', day: '21', weekday: 'sáb' });
  });

  it('formats time-only labels and date keys in Lima without seconds', () => {
    expect(formatLimaTime('2026-11-25T13:00:00Z')).toBe('08:00');
    expect(limaDateKey('2026-11-25T02:00:00Z')).toBe('2026-11-24');
    expect(limaDateKey('2026-11-25')).toBe('2026-11-25');
  });

  it('formats the duration between departure and arrival', () => {
    expect(formatTripDuration('2026-11-25T13:00:00Z', '2026-11-25T14:30:00Z')).toBe('1 h 30 min');
  });
});
