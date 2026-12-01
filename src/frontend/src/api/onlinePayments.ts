import { authenticatedFetch } from '@/api/authenticatedFetch';

export interface PaymentCheckoutConfiguration { publicKey: string; currency: string; amountUnit: 'decimal'; provider: 'Fake' | 'MercadoPago' }
export interface OnlinePaymentResult { paymentId: string; status: 'Pending' | 'Approved' | 'Rejected' | 'Error' | 'Refunded'; userMessage?: string | null }
export interface OnlinePaymentCardData { token: string; paymentMethodId: string; installments: number; identificationType?: string; identificationNumber?: string }

interface ProblemResponse { title?: string; detail?: string }

async function ensureSuccess(response: Response) {
  if (response.ok) return;
  const problem = await response.json().catch(() => ({})) as ProblemResponse;
  throw new Error(problem.detail ?? problem.title ?? `La solicitud falló (${response.status}).`);
}

export async function getPaymentCheckoutConfiguration(): Promise<PaymentCheckoutConfiguration> {
  const response = await fetch('/api/v1/payments/config', { headers: { Accept: 'application/json' } });
  await ensureSuccess(response);
  return await response.json() as PaymentCheckoutConfiguration;
}

export async function startOnlinePayment(reservationId: string, accessToken: string, clientRequestId: string, card: OnlinePaymentCardData | string): Promise<OnlinePaymentResult> {
  const payment = typeof card === 'string' ? { token: card } : {
    token: card.token,
    paymentMethodId: card.paymentMethodId,
    installments: card.installments,
    identificationType: card.identificationType,
    identificationNumber: card.identificationNumber,
  };
  const response = await authenticatedFetch(`/api/v1/reservations/${encodeURIComponent(reservationId)}/payments`, accessToken, {
    method: 'POST', headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify({ clientRequestId, ...payment }),
  });
  await ensureSuccess(response);
  return await response.json() as OnlinePaymentResult;
}

