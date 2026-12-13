/** Estilos compartidos entre el plano de asientos y su leyenda para que ambos nunca se desincronicen. */
export const seatSize = 'h-11 w-11 sm:h-14 sm:w-14';

const occupiedPattern = '[background-image:repeating-linear-gradient(135deg,transparent_0,transparent_5px,rgba(98,112,108,.24)_5px,rgba(98,112,108,.24)_6px)]';

export const seatTone = {
  available: 'border-primary-600 bg-white text-primary-700 hover-fine:bg-primary-100',
  selected: 'border-primary-800 bg-primary-700 text-white',
  held: 'border-dashed border-accent-600 bg-accent-100 text-neutral-700',
  occupied: `border-neutral-300 bg-neutral-200 text-neutral-600 line-through ${occupiedPattern}`,
} as const;
