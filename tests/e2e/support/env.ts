export function readAgentPassword(): string | undefined {
  const password = process.env.E2E_AGENT_PASSWORD?.trim();
  return password || undefined;
}
