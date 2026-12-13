import { downloadReservationTickets, formatSeatList, groupTicketsByPassenger, hasMultipleFloors, saveBlobAsFile } from '@/lib/ticketDownloads';

const ticket = (seatNumber: number, passengerKey: string | undefined, firstNames = 'Ana', lastNames = 'Quispe') => ({ reservationSeatId: `rs-${seatNumber}`, seatNumber, floor: 1, passengerKey, firstNames, lastNames });

describe('formatSeatList', () => {
  it('usa singular, «y» y comas', () => {
    expect(formatSeatList([2])).toBe('Asiento 2');
    expect(formatSeatList([3, 1])).toBe('Asientos 1 y 3');
    expect(formatSeatList([4, 1, 3])).toBe('Asientos 1, 3 y 4');
    expect(formatSeatList([])).toBe('Asientos —');
  });
});

describe('groupTicketsByPassenger', () => {
  it('agrupa por clave, ordena por menor asiento y arma «Nombre · Asientos»', () => {
    const groups = groupTicketsByPassenger([ticket(4, 'k1'), ticket(2, 'k2', 'Luis', 'Rojas'), ticket(1, 'k1'), ticket(3, 'k1')]);
    expect(groups.map(group => group.key)).toEqual(['k1', 'k2']);
    expect(groups[0]).toMatchObject({ name: 'Ana Quispe', seatNumbers: [1, 3, 4], label: 'Ana Quispe · Asientos 1, 3 y 4' });
    expect(groups[1].label).toBe('Luis Rojas · Asiento 2');
  });

  it('ordena los grupos por su asiento menor aunque lleguen desordenados', () => {
    const groups = groupTicketsByPassenger([ticket(5, 'b', 'Luis', 'Rojas'), ticket(2, 'a')]);
    expect(groups.map(group => group.key)).toEqual(['a', 'b']);
  });

  it('usa reservationSeatId cuando falta passengerKey y «Pasajero» cuando falta el nombre', () => {
    const groups = groupTicketsByPassenger([ticket(1, undefined, '', ''), { ...ticket(2, ''), firstNames: undefined, lastNames: undefined }]);
    expect(groups.map(group => group.key)).toEqual(['rs-1', 'rs-2']);
    expect(groups[0].label).toBe('Pasajero · Asiento 1');
  });
});

describe('hasMultipleFloors', () => {
  it('solo es verdadero con más de un piso', () => {
    expect(hasMultipleFloors([{ floor: 1 }, { floor: 1 }, {}])).toBe(false);
    expect(hasMultipleFloors([{ floor: 1 }, { floor: 2 }])).toBe(true);
  });
});

describe('downloadReservationTickets', () => {
  const file = (name: string) => ({ blob: new Blob(['%PDF']), fileName: name });

  it('con un pasajero hace una sola descarga sin filtro y sin pausa', async () => {
    const fetchPdf = jest.fn().mockResolvedValue(file('RA-1.pdf'));
    const save = jest.fn();
    const pause = jest.fn().mockResolvedValue(undefined);
    const count = await downloadReservationTickets({ reservationId: 'r1', accessToken: 't', groups: [{ key: 'k1' }], fetchPdf, save, pause });
    expect(count).toBe(1);
    expect(fetchPdf).toHaveBeenCalledTimes(1);
    expect(fetchPdf).toHaveBeenCalledWith('r1', 't');
    expect(save).toHaveBeenCalledWith(expect.any(Blob), 'RA-1.pdf');
    expect(pause).not.toHaveBeenCalled();
  });

  it('con varios pasajeros descarga uno tras otro con pausa entre ellos', async () => {
    const order: string[] = [];
    const fetchPdf = jest.fn(async (_id: string, _token: string, key?: string) => { order.push(`fetch:${key}`); return file(`${key}.pdf`); });
    const save = jest.fn((_blob: Blob, name: string) => { order.push(`save:${name}`); });
    const pause = jest.fn(async () => { order.push('pause'); });
    const count = await downloadReservationTickets({ reservationId: 'r1', accessToken: 't', groups: [{ key: 'a' }, { key: 'b' }, { key: 'c' }], fetchPdf, save, pause, pauseMs: 700 });
    expect(count).toBe(3);
    expect(fetchPdf).toHaveBeenNthCalledWith(1, 'r1', 't', 'a');
    expect(fetchPdf).toHaveBeenNthCalledWith(3, 'r1', 't', 'c');
    expect(pause).toHaveBeenCalledTimes(2);
    expect(pause).toHaveBeenCalledWith(700);
    expect(order).toEqual(['fetch:a', 'save:a.pdf', 'pause', 'fetch:b', 'save:b.pdf', 'pause', 'fetch:c', 'save:c.pdf']);
  });

  it('se detiene si una descarga falla', async () => {
    const fetchPdf = jest.fn().mockResolvedValueOnce(file('a.pdf')).mockRejectedValueOnce(new Error('falla'));
    const save = jest.fn();
    await expect(downloadReservationTickets({ reservationId: 'r1', accessToken: 't', groups: [{ key: 'a' }, { key: 'b' }, { key: 'c' }], fetchPdf, save, pause: async () => undefined })).rejects.toThrow('falla');
    expect(fetchPdf).toHaveBeenCalledTimes(2);
    expect(save).toHaveBeenCalledTimes(1);
  });

  it('usa la pausa real (temporizador) cuando no se inyecta ninguna', async () => {
    jest.useFakeTimers();
    try {
      const fetchPdf = jest.fn().mockResolvedValue(file('x.pdf'));
      const promise = downloadReservationTickets({ reservationId: 'r1', accessToken: 't', groups: [{ key: 'a' }, { key: 'b' }], fetchPdf, save: jest.fn() });
      await jest.advanceTimersByTimeAsync(700);
      await expect(promise).resolves.toBe(2);
    } finally { jest.useRealTimers(); }
  });
});

describe('saveBlobAsFile', () => {
  it('agrega el enlace al DOM, lo quita y revoca la URL con retraso', () => {
    jest.useFakeTimers();
    const createObjectURL = jest.fn(() => 'blob:pdf');
    const revokeObjectURL = jest.fn();
    Object.assign(URL, { createObjectURL, revokeObjectURL });
    const click = jest.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(document.body.contains(this)).toBe(true);
      expect(this.download).toBe('RA-1.pdf');
    });
    try {
      saveBlobAsFile(new Blob(['%PDF']), 'RA-1.pdf');
      expect(click).toHaveBeenCalledTimes(1);
      expect(document.querySelector('a[download]')).toBeNull();
      expect(revokeObjectURL).not.toHaveBeenCalled();
      jest.advanceTimersByTime(4000);
      expect(revokeObjectURL).toHaveBeenCalledWith('blob:pdf');
    } finally { click.mockRestore(); jest.useRealTimers(); }
  });
});
