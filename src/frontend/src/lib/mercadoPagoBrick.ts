export interface MercadoPagoCardPaymentFormData {
  token: string;
  payment_method_id: string;
  installments: number;
  payer?: { email?: string; identification?: { type?: string; number?: string } };
}

export interface MercadoPagoBrickController { unmount(): Promise<void> | void; getFormData?(): Promise<MercadoPagoCardPaymentFormData> }

export interface MercadoPagoCardPaymentSettings {
  initialization: { amount: number; payer: { email: string } };
  customization: { paymentMethods: { maxInstallments: number }; visual?: { hidePaymentButton?: boolean; style?: { theme?: string; customVariables?: Record<string, string> } } };
  callbacks: {
    onReady?: () => void;
    onSubmit: (formData: MercadoPagoCardPaymentFormData) => Promise<void>;
    onError?: (error: unknown) => void;
  };
}

interface MercadoPagoInstance {
  bricks(): { create(type: 'cardPayment', containerId: string, settings: MercadoPagoCardPaymentSettings): Promise<MercadoPagoBrickController> };
}

type MercadoPagoConstructor = new (publicKey: string, options: { locale: 'es-PE' }) => MercadoPagoInstance;

declare global {
  interface Window { MercadoPago?: MercadoPagoConstructor }
}

let scriptPromise: Promise<MercadoPagoConstructor> | null = null;

export function loadMercadoPago(): Promise<MercadoPagoConstructor> {
  if (window.MercadoPago) return Promise.resolve(window.MercadoPago);
  if (scriptPromise) return scriptPromise;

  scriptPromise = new Promise<MercadoPagoConstructor>((resolve, reject) => {
    let script = document.querySelector<HTMLScriptElement>('script[data-mercadopago-sdk]');
    const loaded = () => window.MercadoPago ? resolve(window.MercadoPago) : reject(new Error('MercadoPago.js no quedó disponible.'));
    const failed = () => { scriptPromise = null; reject(new Error('No se pudo cargar MercadoPago.js.')); };
    if (!script) {
      script = document.createElement('script');
      script.src = 'https://sdk.mercadopago.com/js/v2';
      script.async = true;
      script.dataset.mercadopagoSdk = 'true';
      script.addEventListener('load', loaded, { once: true });
      script.addEventListener('error', failed, { once: true });
      document.head.append(script);
    } else if (window.MercadoPago) loaded();
    else {
      script.addEventListener('load', loaded, { once: true });
      script.addEventListener('error', failed, { once: true });
    }
  });
  return scriptPromise;
}

export async function mountMercadoPagoCardPayment(
  publicKey: string,
  settings: MercadoPagoCardPaymentSettings,
  containerId = 'mercadopago-card-form',
): Promise<MercadoPagoBrickController> {
  const MercadoPago = await loadMercadoPago();
  const mercadoPago = new MercadoPago(publicKey, { locale: 'es-PE' });
  return mercadoPago.bricks().create('cardPayment', containerId, settings);
}
