import { act, render } from '@testing-library/react';
import { installFakeIntersectionObserver, uninstallFakeIntersectionObserver, fakeObservers } from '@/test/fakeIntersectionObserver';
import { useOutOfView } from '@/lib/useOutOfView';

function Probe() {
  const { ref, outOfView } = useOutOfView();
  return <div><div ref={ref}>objetivo</div><span data-testid="estado">{String(outOfView)}</span></div>;
}

describe('useOutOfView', () => {
  afterEach(() => uninstallFakeIntersectionObserver());

  it('observa con el margen del encabezado y reporta salida por arriba', () => {
    installFakeIntersectionObserver();
    const { getByTestId, unmount } = render(<Probe />);
    expect(fakeObservers[0].options).toEqual({ rootMargin: '-64px 0px 0px 0px', threshold: 0 });
    expect(getByTestId('estado')).toHaveTextContent('false');
    act(() => fakeObservers[0].trigger(false, -200));
    expect(getByTestId('estado')).toHaveTextContent('true');
    act(() => fakeObservers[0].trigger(true, 100));
    expect(getByTestId('estado')).toHaveTextContent('false');
    unmount();
    expect(fakeObservers[0].disconnected).toBe(true);
  });

  it('no reporta salida cuando el elemento queda por debajo', () => {
    installFakeIntersectionObserver();
    const { getByTestId } = render(<Probe />);
    act(() => fakeObservers[0].trigger(false, 900));
    expect(getByTestId('estado')).toHaveTextContent('false');
  });

  it('devuelve false sin IntersectionObserver', () => {
    uninstallFakeIntersectionObserver();
    const { getByTestId } = render(<Probe />);
    expect(getByTestId('estado')).toHaveTextContent('false');
  });
});
