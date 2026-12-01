import { useEffect, useRef, useState } from 'react';
import { Check, Copy } from 'lucide-react';

export function TemporaryPasswordDialog({ password, onCopied }: { password: string; onCopied: () => void }) {
  const [copied, setCopied] = useState(false);
  const dialogRef = useRef<HTMLElement>(null);
  const previousFocus = useRef<HTMLElement | null>(null);
  useEffect(() => {
    previousFocus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    dialogRef.current?.querySelector<HTMLButtonElement>('button')?.focus();
    function trapFocus(event: KeyboardEvent) {
      if (event.key !== 'Tab' || !dialogRef.current) return;
      const buttons = [...dialogRef.current.querySelectorAll<HTMLButtonElement>('button:not(:disabled)')];
      if (!buttons.length) return;
      if (event.shiftKey && document.activeElement === buttons[0]) { event.preventDefault(); buttons.at(-1)?.focus(); }
      else if (!event.shiftKey && document.activeElement === buttons.at(-1)) { event.preventDefault(); buttons[0].focus(); }
    }
    document.addEventListener('keydown', trapFocus);
    return () => { document.removeEventListener('keydown', trapFocus); previousFocus.current?.focus(); };
  }, []);
  async function copyPassword() {
    try {
      await navigator.clipboard.writeText(password);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  }

  return <div className="fixed inset-0 z-50 grid place-items-center bg-neutral-950/40 p-4" role="presentation">
    <section aria-labelledby="temporary-password-title" aria-modal="true" className="w-full max-w-md rounded-2xl bg-white p-6 shadow-2xl" ref={dialogRef} role="dialog" tabIndex={-1}>
      <h2 className="font-display text-xl font-semibold text-neutral-900" id="temporary-password-title">Contraseña temporal</h2>
      <p className="mt-2 text-sm text-neutral-600">Compártela de forma privada. No se volverá a mostrar.</p>
      <code className="mt-4 block rounded-xl border border-neutral-200 bg-neutral-50 px-4 py-3 text-center text-lg font-semibold tracking-wide text-neutral-900">{password}</code>
      <div className="mt-5 flex justify-end gap-2">
        <button className="inline-flex min-h-10 items-center gap-2 rounded-button border border-neutral-200 px-4 text-sm font-semibold text-neutral-700" onClick={() => void copyPassword()} type="button">
          {copied ? <Check aria-hidden="true" size={16} /> : <Copy aria-hidden="true" size={16} />}{copied ? 'Copiada' : 'Copiar'}
        </button>
        <button className="min-h-10 rounded-button bg-primary-700 px-4 text-sm font-semibold text-white" onClick={onCopied} type="button">Ya la copié</button>
      </div>
    </section>
  </div>;
}
