interface AssistantResponse {
  reply: string;
  interpretation: {
    origin: string | null;
    destination: string | null;
    date: string | null;
    departureFrom: string | null;
    departureTo: string | null;
  };
  trips: unknown[];
  clarificationQuestion: string | null;
  faqTopic: string | null;
  aiGenerated: boolean;
}

describe('public travel assistant API', () => {
  const baseUrl = (process.env.API_BASE_URL ?? 'http://127.0.0.1:8080').replace(/\/$/, '');

  it('returns the stable public response for a valid query without authentication', async () => {
    const response = await fetch(`${baseUrl}/api/v1/assistant/trip-query`, {
      method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
      body: JSON.stringify({ message: 'Quiero viajar mañana a Huanta en la tarde' }),
    });
    const body = await response.json() as AssistantResponse;
    expect(response.status).toBe(200);
    expect(body).toEqual(expect.objectContaining({
      reply: expect.any(String),
      interpretation: expect.objectContaining({ origin: 'Ayacucho', destination: 'Huanta', date: expect.any(String) }),
      aiGenerated: true,
    }));
    // fetch nativo crea los arreglos en otro contexto de Node: expect.any(Array) falla aunque sea un arreglo.
    expect(Array.isArray(body.trips)).toBe(true);
    expect(body.interpretation.departureFrom).toMatch(/^\d{2}:\d{2}$/);
  });

  it('returns ValidationProblemDetails for a missing or too short message', async () => {
    const response = await fetch(`${baseUrl}/api/v1/assistant/trip-query`, {
      method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/problem+json' },
      body: JSON.stringify({ message: '  ' }),
    });
    const problem = await response.json() as { status?: number; errors?: Record<string, string[]> };
    expect(response.status).toBe(400);
    expect(problem.status).toBe(400);
    expect(problem.errors).toHaveProperty('message');
  });
});
