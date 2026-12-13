import { act, render, screen } from '@testing-library/react';
import { formatHoldRemaining, HoldCountdown, holdSecondsLeft, isHoldExpired } from '@/components/passenger/HoldCountdown';

const expires = '2026-12-01T10:10:00Z';
const at = (iso: string) => Date.parse(iso);

describe('formato del tiempo de retención', () => {
  it('muestra minutos y segundos con dos cifras', () => {
    expect(formatHoldRemaining(expires, at('2026-12-01T10:00:00Z'))).toBe('10:00');
    expect(formatHoldRemaining(expires, at('2026-12-01T10:00:18Z'))).toBe('09:42');
    expect(formatHoldRemaining(expires, at('2026-12-01T10:09:59.500Z'))).toBe('00:01');
  });

  it('nunca baja de cero y marca la expiración', () => {
    expect(formatHoldRemaining(expires, at('2026-12-01T10:30:00Z'))).toBe('00:00');
    expect(isHoldExpired(expires, at('2026-12-01T10:10:00Z'))).toBe(true);
    expect(isHoldExpired(expires, at('2026-12-01T10:09:59Z'))).toBe(false);
  });

  it('trata una fecha inválida como no expirada y sin tiempo', () => {
    expect(holdSecondsLeft('no-es-fecha', Date.now())).toBeNull();
    expect(formatHoldRemaining('no-es-fecha', Date.now())).toBe('--:--');
    expect(isHoldExpired('no-es-fecha', Date.now())).toBe(false);
  });
});

describe('HoldCountdown', () => {
  it('muestra el tiempo restante recibido de la API con la etiqueta indicada', () => {
    render(<HoldCountdown expiresAtUtc={expires} now={at('2026-12-01T10:00:18Z')} label="Paga antes de" />);
    const timer = screen.getByRole('timer');
    expect(timer).toHaveTextContent('Paga antes de');
    expect(timer).toHaveTextContent('09:42');
    expect(timer).not.toHaveAttribute('data-urgent');
  });

  it('marca como urgente el último minuto', () => {
    render(<HoldCountdown expiresAtUtc={expires} now={at('2026-12-01T10:09:30Z')} />);
    expect(screen.getByRole('timer')).toHaveAttribute('data-urgent', 'true');
    expect(screen.getByRole('timer')).toHaveTextContent('Tus asientos están reservados 00:30');
  });

  it('al llegar a cero informa la expiración y ofrece volver a elegir asiento', () => {
    render(<HoldCountdown expiresAtUtc={expires} now={at('2026-12-01T10:10:00Z')} expiredAction={<a href="/asientos">Elegir asientos</a>} />);
    expect(screen.queryByRole('timer')).not.toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('La retención de tus asientos expiró');
    expect(screen.getByRole('link', { name: 'Elegir asientos' })).toHaveAttribute('href', '/asientos');
  });

  it('avanza cada segundo por sí solo sin extender la retención', () => {
    jest.useFakeTimers();
    jest.setSystemTime(at('2026-12-01T10:09:58Z'));
    render(<HoldCountdown expiresAtUtc={expires} />);
    expect(screen.getByRole('timer')).toHaveTextContent('00:02');
    act(() => { jest.advanceTimersByTime(1000); });
    expect(screen.getByRole('timer')).toHaveTextContent('00:01');
    act(() => { jest.advanceTimersByTime(1000); });
    expect(screen.getByRole('alert')).toHaveTextContent('expiró');
    jest.useRealTimers();
  });
});
