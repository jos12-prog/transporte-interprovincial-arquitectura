import type { TripSearchResult } from '@/api/trips';

export interface TravelAssistantResponse {
  reply: string;
  faqTopic: 'como_reservar' | 'metodos_pago' | 'retencion_asientos' | 'descargar_pasaje' | 'cuenta_requerida' | 'documentos_abordar' | null;
  interpretation: {
    origin: string | null;
    destination: string | null;
    date: string | null;
    departureFrom: string | null;
    departureTo: string | null;
    maxPrice: number | null;
  };
  trips: TripSearchResult[];
  clarificationQuestion: string | null;
  aiGenerated: boolean;
}

export type TravelAssistantContext = TravelAssistantResponse['interpretation'];

export class TravelAssistantApiError extends Error {
  constructor(public readonly status: number) {
    super(status === 429 ? 'rate-limit' : status === 503 ? 'unavailable' : 'request-failed');
  }
}

export async function queryTravelAssistant(message: string, context?: TravelAssistantContext, signal?: AbortSignal): Promise<TravelAssistantResponse> {
  const response = await fetch('/api/v1/assistant/trip-query', {
    method: 'POST',
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify({ message, ...(context ? { context } : {}) }),
    signal,
  });
  if (!response.ok) throw new TravelAssistantApiError(response.status);
  return await response.json() as TravelAssistantResponse;
}
