import { useEffect, useState } from 'react';

/** Alto del encabezado fijo (h-16): el elemento «sale de vista» cuando queda tras él. */
const HEADER_OFFSET = 64;

/**
 * Indica si el elemento observado salió de la pantalla por arriba (al bajar).
 * Sin IntersectionObserver devuelve siempre false. Usa `ref` como callback ref del elemento.
 */
export function useOutOfView() {
  const [node, setNode] = useState<HTMLElement | null>(null);
  const [outOfView, setOutOfView] = useState(false);
  useEffect(() => {
    if (!node || typeof IntersectionObserver === 'undefined') { setOutOfView(false); return undefined; }
    const observer = new IntersectionObserver(entries => {
      const entry = entries[entries.length - 1];
      if (entry) setOutOfView(!entry.isIntersecting && entry.boundingClientRect.top < HEADER_OFFSET);
    }, { rootMargin: `-${HEADER_OFFSET}px 0px 0px 0px`, threshold: 0 });
    observer.observe(node);
    return () => observer.disconnect();
  }, [node]);
  return { ref: setNode, outOfView };
}
