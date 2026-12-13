import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { DownloadTicketsButton } from '@/components/passenger/DownloadTicketsButton';

const tickets = [
  { reservationSeatId: 'rs-1', seatNumber: 1, floor: 1, ticketCode: 'RA-T1', status: 'Confirmed', passengerKey: 'k1', firstNames: 'Ana', lastNames: 'Quispe' },
  { reservationSeatId: 'rs-3', seatNumber: 3, floor: 1, ticketCode: 'RA-T3', status: 'Confirmed', passengerKey: 'k1', firstNames: 'Ana', lastNames: 'Quispe' },
  { reservationSeatId: 'rs-2', seatNumber: 2, floor: 1, ticketCode: 'RA-T2', status: 'Confirmed', passengerKey: 'k2', firstNames: 'Luis', lastNames: 'Rojas' },
];
const file = { blob: new Blob(['%PDF']), fileName: 'x.pdf' };

describe('DownloadTicketsButton', () => {
  it('es un único botón «Descargar pasajes» y descarga un PDF por pasajero', async () => {
    const fetchPdf = jest.fn().mockResolvedValue(file);
    const save = jest.fn();
    render(<DownloadTicketsButton reservationId="r1" tickets={tickets} accessToken="t" downloader={{ fetchPdf, save, pause: async () => undefined }} />);
    expect(screen.getAllByRole('button')).toHaveLength(1);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    await waitFor(() => expect(save).toHaveBeenCalledTimes(2));
    expect(fetchPdf).toHaveBeenNthCalledWith(1, 'r1', 't', 'k1');
    expect(fetchPdf).toHaveBeenNthCalledWith(2, 'r1', 't', 'k2');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Descargar pasajes' })).toBeEnabled());
  });

  it('con un solo pasajero hace una descarga sin filtro', async () => {
    const fetchPdf = jest.fn().mockResolvedValue(file);
    const save = jest.fn();
    render(<DownloadTicketsButton reservationId="r1" tickets={tickets.slice(0, 2)} accessToken="t" downloader={{ fetchPdf, save }} />);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    await waitFor(() => expect(save).toHaveBeenCalledTimes(1));
    expect(fetchPdf).toHaveBeenCalledWith('r1', 't');
  });

  it('muestra «Descargando…» deshabilitado mientras descarga', async () => {
    let finish: (value: typeof file) => void = () => undefined;
    const fetchPdf = jest.fn(() => new Promise<typeof file>(resolve => { finish = resolve; }));
    render(<DownloadTicketsButton reservationId="r1" tickets={tickets.slice(0, 2)} accessToken="t" downloader={{ fetchPdf, save: jest.fn() }} />);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    expect(await screen.findByRole('button', { name: 'Descargando…' })).toBeDisabled();
    finish(file);
    expect(await screen.findByRole('button', { name: 'Descargar pasajes' })).toBeEnabled();
  });

  it('informa el error en español y permite reintentar', async () => {
    const fetchPdf = jest.fn().mockRejectedValue(new Error('Failed to fetch'));
    render(<DownloadTicketsButton reservationId="r1" tickets={tickets.slice(0, 2)} accessToken="t" downloader={{ fetchPdf, save: jest.fn() }} />);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos descargar tus pasajes');
    expect(screen.getByRole('button', { name: 'Descargar pasajes' })).toBeEnabled();
  });

  it('no muestra el texto técnico en inglés del servidor', async () => {
    const fetchPdf = jest.fn().mockRejectedValue(new Error('The ticket was not found.'));
    render(<DownloadTicketsButton reservationId="r1" tickets={tickets.slice(0, 2)} accessToken="t" downloader={{ fetchPdf, save: jest.fn() }} />);
    fireEvent.click(screen.getByRole('button', { name: 'Descargar pasajes' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos descargar tus pasajes. Inténtalo de nuevo.');
  });
});
