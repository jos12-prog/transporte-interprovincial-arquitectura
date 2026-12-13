import { downloadReservationTicketsPdf, parseContentDispositionFileName } from '@/api/reservations';

describe('parseContentDispositionFileName', () => {
  it('lee filename y filename* y limpia caracteres peligrosos', () => {
    expect(parseContentDispositionFileName('attachment; filename="RA-V0001.pdf"')).toBe('RA-V0001.pdf');
    expect(parseContentDispositionFileName('attachment; filename=RA-V0001-ana-quispe.pdf; size=3')).toBe('RA-V0001-ana-quispe.pdf');
    expect(parseContentDispositionFileName("attachment; filename*=UTF-8''RA-V0001-ni%C3%B1o.pdf")).toBe('RA-V0001-ni-o.pdf');
    expect(parseContentDispositionFileName('attachment; filename="../../etc/pasajes"')).toBe('pasajes.pdf');
  });

  it('usa el nombre de respaldo si no hay encabezado válido', () => {
    expect(parseContentDispositionFileName(null)).toBe('pasajes.pdf');
    expect(parseContentDispositionFileName('attachment')).toBe('pasajes.pdf');
    expect(parseContentDispositionFileName("attachment; filename*=UTF-8''%E0%A4%A", 'x.pdf')).toBe('x.pdf');
    expect(parseContentDispositionFileName('attachment; filename=""', 'x.pdf')).toBe('x.pdf');
  });
});

describe('downloadReservationTicketsPdf', () => {
  afterEach(() => jest.restoreAllMocks());

  it('pide el PDF de la reserva con la clave codificada y devuelve blob y nombre', async () => {
    const blob = new Blob(['%PDF']);
    const fetchMock = jest.fn().mockResolvedValue({ ok: true, status: 200, headers: new Headers({ 'Content-Disposition': 'attachment; filename="RA-V1-ana.pdf"' }), blob: async () => blob });
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: fetchMock });
    const result = await downloadReservationTicketsPdf('res 1', 'token', 'key/1');
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/me/reservations/res%201/tickets.pdf?passenger=key%2F1');
    expect(result).toEqual({ blob, fileName: 'RA-V1-ana.pdf' });
  });

  it('sin clave no envía passenger y usa el nombre de respaldo si faltan encabezados', async () => {
    const fetchMock = jest.fn().mockResolvedValue({ ok: true, status: 200, blob: async () => new Blob(['%PDF']) });
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: fetchMock });
    const result = await downloadReservationTicketsPdf('res-1', 'token');
    expect(fetchMock.mock.calls[0][0]).toBe('/api/v1/me/reservations/res-1/tickets.pdf');
    expect(result.fileName).toBe('pasajes.pdf');
  });

  it('propaga el detalle del problema cuando la API responde error', async () => {
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue({ ok: false, status: 404, json: async () => ({ detail: 'No encontramos tus pasajes.' }) }) });
    await expect(downloadReservationTicketsPdf('res-1', 'token')).rejects.toThrow('No encontramos tus pasajes.');
  });
});
