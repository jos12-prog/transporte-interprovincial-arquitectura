import type { InputHTMLAttributes } from 'react';

export function AuthField({ label, id, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string; id: string }) {
  return (
    <label className="block text-[13px] font-semibold text-white/90" htmlFor={id}>
      {label}
      <input {...props} id={id} className="auth-dark-input mt-2 h-12 w-full rounded-button border border-white/20 bg-white/[.05] px-3 text-sm font-normal text-white outline-none transition-colors duration-150 placeholder:text-white/45 focus:border-accent-500 focus:bg-white/[.08] focus:ring-4 focus:ring-accent-500/15" />
    </label>
  );
}
