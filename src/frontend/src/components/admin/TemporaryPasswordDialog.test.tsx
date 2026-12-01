import { fireEvent, render, screen } from '@testing-library/react';
import { TemporaryPasswordDialog } from './TemporaryPasswordDialog';

describe('TemporaryPasswordDialog', () => {
  it('reveals the password once and closes only after acknowledgement', () => {
    const onCopied = jest.fn();
    render(<TemporaryPasswordDialog password="Temporary123" onCopied={onCopied} />);
    expect(screen.getByText('Temporary123')).toBeInTheDocument();
    expect(screen.getByText('Compártela de forma privada. No se volverá a mostrar.')).toBeInTheDocument();
    fireEvent.keyDown(document, { key: 'Escape' });
    expect(onCopied).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Ya la copié' }));
    expect(onCopied).toHaveBeenCalledTimes(1);
  });

  it('copies the visible temporary password', async () => {
    const writeText = jest.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } });
    render(<TemporaryPasswordDialog password="Temporary123" onCopied={jest.fn()} />);
    fireEvent.click(screen.getByRole('button', { name: 'Copiar' }));
    expect(await screen.findByRole('button', { name: 'Copiada' })).toBeInTheDocument();
    expect(writeText).toHaveBeenCalledWith('Temporary123');
  });
});
