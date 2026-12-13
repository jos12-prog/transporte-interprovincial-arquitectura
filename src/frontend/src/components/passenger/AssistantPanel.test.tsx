import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { AssistantPanel } from '@/components/passenger/AssistantPanel';
import { queryTravelAssistant, TravelAssistantApiError } from '@/api/travelAssistant';

jest.mock('@/api/travelAssistant', () => ({
  queryTravelAssistant: jest.fn(),
  TravelAssistantApiError: class extends Error { constructor(public status: number) { super('api'); } },
}));

const mockQuery = jest.mocked(queryTravelAssistant);
const response = {
  reply: 'Encontré 1 viaje de Ayacucho a Huanta.',
  faqTopic: null,
  interpretation: { origin: 'Ayacucho', destination: 'Huanta', date: '2026-12-14', departureFrom: null, departureTo: null, maxPrice: null },
  trips: [{ tripId: 'trip-1', companyId: 'company-1', companyName: 'Andes Express', agencyId: 'agency-1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-14T11:00:00Z', arrivalAtUtc: '2026-12-14T12:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 20, currency: 'PEN', availableSeats: 4 }],
  clarificationQuestion: null,
  aiGenerated: true,
};

function renderPanel(onClose = jest.fn()) {
  return { ...render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AssistantPanel onClose={onClose} /></MemoryRouter>), onClose };
}

describe('AssistantPanel', () => {
  beforeEach(() => { mockQuery.mockReset(); });

  it('shows examples, counter and fixed AI notice, then renders real trip cards and navigation', async () => {
    mockQuery.mockResolvedValue(response);
    renderPanel();
    expect(screen.getByRole('dialog', { name: 'Asistente de viaje' })).toBeInTheDocument();
    expect(screen.getByText('0/300')).toBeInTheDocument();
    expect(screen.getByText('Respuestas interpretadas con IA. Verifica el viaje antes de pagar.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Mañana a Huanta en la tarde' }));
    expect(screen.getByText('Buscando viajes…')).toBeInTheDocument();
    expect(await screen.findByText('Encontré 1 viaje de Ayacucho a Huanta.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Elegir asiento/ })).toHaveAttribute('href', '/pasajero/viajes/trip-1/asientos');
    expect(screen.getByRole('link', { name: /Ver todos en resultados/ })).toBeInTheDocument();
    expect(screen.getByText(/Toyota Avanza/)).toBeInTheDocument();
    expect(screen.getByText('4 asientos libres')).toBeInTheDocument();
  });

  it('renders safe localized 429 and 503 errors', async () => {
    mockQuery.mockRejectedValueOnce(new TravelAssistantApiError(429));
    renderPanel();
    fireEvent.click(screen.getByRole('button', { name: 'Mañana a Huanta en la tarde' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Hiciste muchas consultas. Espera un minuto.');

    mockQuery.mockRejectedValueOnce(new TravelAssistantApiError(503));
    fireEvent.change(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' }), { target: { value: 'viajar a Huanta' } });
    fireEvent.click(screen.getByRole('button', { name: 'Enviar' }));
    await waitFor(() => expect(screen.getByText('El asistente no está disponible ahora. Usa el buscador.')).toBeInTheDocument());
    expect(screen.getByRole('link', { name: 'Ir al buscador' })).toHaveAttribute('href', '/pasajero');
  });

  it('shows compact clarification and no-results bubbles with contextual quick actions', async () => {
    const noTrips = {
      ...response,
      reply: 'No hay viajes de Ayacucho a Huanta el dom 13 dic. Prueba otra fecha.',
      trips: [],
      clarificationQuestion: null,
    };
    mockQuery.mockResolvedValueOnce(noTrips).mockResolvedValueOnce(noTrips).mockResolvedValueOnce(response);
    renderPanel();

    fireEvent.change(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' }), { target: { value: 'Mañana a Huanta' } });
    fireEvent.click(screen.getByRole('button', { name: 'Enviar' }));
    expect(await screen.findByText(noTrips.reply)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Probar mañana' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ver otra ruta' })).toBeInTheDocument();
    expect(screen.getByRole('log', { name: 'Conversación con el asistente' })).toHaveTextContent(noTrips.reply);
    expect(screen.queryByText('No encontramos viajes')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Probar mañana' }));
    await waitFor(() => expect(mockQuery).toHaveBeenNthCalledWith(2, '¿Y para mañana?', response.interpretation));

    fireEvent.click(screen.getAllByRole('button', { name: 'Ver otra ruta' })[0]);
    expect(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' })).toHaveValue('Quiero viajar a ');
    fireEvent.change(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' }), { target: { value: 'Viaje a Puquio' } });
    fireEvent.click(screen.getByRole('button', { name: 'Enviar' }));
    await waitFor(() => expect(mockQuery).toHaveBeenNthCalledWith(3, 'Viaje a Puquio', undefined));
  });

  it('renders clarification as a compact assistant bubble', async () => {
    mockQuery.mockResolvedValue({ ...response, reply: '¿A qué ciudad deseas viajar?', trips: [], clarificationQuestion: '¿A qué ciudad deseas viajar?' });
    renderPanel();
    fireEvent.change(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' }), { target: { value: 'Quiero viajar mañana' } });
    fireEvent.click(screen.getByRole('button', { name: 'Enviar' }));
    expect(await screen.findByText('¿A qué ciudad deseas viajar?')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /no encontramos/i })).not.toBeInTheDocument();
  });

  it('offers the reservation FAQ example and links its fixed answer to help', async () => {
    mockQuery.mockResolvedValue({
      ...response,
      reply: 'Busca tu ruta y fecha, elige el asiento, completa los datos de cada viajero y paga con tarjeta. Recibirás tu pasaje con QR.',
      trips: [],
      faqTopic: 'como_reservar',
    });
    renderPanel();
    const example = screen.getByRole('button', { name: '¿Cómo hago la reserva?' });
    fireEvent.click(example);

    expect(await screen.findByText(/Busca tu ruta y fecha/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver ayuda' })).toHaveAttribute('href', '/pasajero/ayuda');
    expect(screen.queryByRole('button', { name: 'Probar mañana' })).not.toBeInTheDocument();
  });

  it('closes with Escape and traps focus at the dialog boundary', () => {
    const onClose = jest.fn();
    renderPanel(onClose);
    const close = screen.getAllByRole('button', { name: 'Cerrar asistente' }).at(-1)!;
    close.focus();
    fireEvent.keyDown(document, { key: 'Tab', shiftKey: true });
    expect(screen.getByRole('textbox', { name: '¿A dónde quieres viajar?' })).toHaveFocus();
    fireEvent.keyDown(document, { key: 'Escape' });
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('dialog')).toHaveClass('motion-reduce:animate-none');
  });
});
