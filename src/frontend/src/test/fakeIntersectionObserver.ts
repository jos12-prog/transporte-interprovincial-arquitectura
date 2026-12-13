/** IntersectionObserver falso para pruebas: guarda el callback y deja disparar entradas a mano. */
export class FakeIntersectionObserver {
  disconnected = false;
  /** Elementos observados, para comprobar que cada pantalla observa el nodo correcto. */
  targets: Element[] = [];
  constructor(private callback: IntersectionObserverCallback, public options?: IntersectionObserverInit) { fakeObservers.push(this); }
  observe(target: Element) { this.targets.push(target); }
  unobserve() {}
  takeRecords() { return []; }
  disconnect() { this.disconnected = true; }
  trigger(isIntersecting: boolean, top: number) {
    this.callback([{ isIntersecting, boundingClientRect: { top } as DOMRectReadOnly } as IntersectionObserverEntry], this as unknown as IntersectionObserver);
  }
}

export const fakeObservers: FakeIntersectionObserver[] = [];

export function installFakeIntersectionObserver() {
  fakeObservers.length = 0;
  (window as unknown as { IntersectionObserver: unknown }).IntersectionObserver = FakeIntersectionObserver;
  (globalThis as unknown as { IntersectionObserver: unknown }).IntersectionObserver = FakeIntersectionObserver;
}

export function uninstallFakeIntersectionObserver() {
  fakeObservers.length = 0;
  delete (window as unknown as { IntersectionObserver?: unknown }).IntersectionObserver;
  delete (globalThis as unknown as { IntersectionObserver?: unknown }).IntersectionObserver;
}

/** Último observador conectado (el que sigue vivo tras montar y desmontar efectos). */
export function activeObserver(): FakeIntersectionObserver {
  const observer = [...fakeObservers].reverse().find(item => !item.disconnected);
  if (!observer) throw new Error('No hay un IntersectionObserver conectado.');
  return observer;
}
