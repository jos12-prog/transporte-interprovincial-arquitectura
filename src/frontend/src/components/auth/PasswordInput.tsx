import { useState, type InputHTMLAttributes, type ReactNode } from 'react';
import { Eye, EyeOff } from 'lucide-react';

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> & {
  label: string;
  inputClassName?: string;
  wrapperClassName?: string;
  leadingIcon?: ReactNode;
};

export function PasswordInput({ label, id, name, inputClassName = '', wrapperClassName = '', leadingIcon, ...inputProps }: Props) {
  const [visible, setVisible] = useState(false);
  const inputId = id ?? name;
  return <label className={`grid gap-2 text-sm font-medium ${wrapperClassName}`} htmlFor={inputId}>
    <span>{label}</span>
    <span className="relative block">
      {leadingIcon}
      <input {...inputProps} id={inputId} name={name} type={visible ? 'text' : 'password'} aria-label={label}
        className={`w-full pr-12 ${inputClassName}`} />
      <button aria-label={visible ? 'Ocultar contraseña' : 'Mostrar contraseña'} aria-pressed={visible}
        className="absolute right-1.5 top-1/2 grid h-9 w-9 -translate-y-1/2 place-items-center rounded-lg text-neutral-500 hover:bg-neutral-100 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-700"
        onClick={() => setVisible(value => !value)} type="button">
        {visible ? <EyeOff aria-hidden="true" size={18} /> : <Eye aria-hidden="true" size={18} />}
      </button>
    </span>
  </label>;
}
