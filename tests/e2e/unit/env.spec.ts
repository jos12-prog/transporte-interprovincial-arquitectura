import { expect, test } from '@playwright/test';
import { readAgentPassword } from '../support/env';

test('devuelve undefined si E2E_AGENT_PASSWORD falta o está vacía', () => {
  const original = process.env.E2E_AGENT_PASSWORD;
  try {
    delete process.env.E2E_AGENT_PASSWORD;
    expect(readAgentPassword()).toBeUndefined();
    process.env.E2E_AGENT_PASSWORD = '   ';
    expect(readAgentPassword()).toBeUndefined();
  } finally {
    if (original === undefined) delete process.env.E2E_AGENT_PASSWORD;
    else process.env.E2E_AGENT_PASSWORD = original;
  }
});

test('lee la variable sin transformarla en salida de consola', () => {
  const original = process.env.E2E_AGENT_PASSWORD;
  const generatedPassword = `E2e-${Date.now()}-${Math.random().toString(36).slice(2)}!`;
  try {
    process.env.E2E_AGENT_PASSWORD = generatedPassword;
    expect(readAgentPassword()).toBe(generatedPassword);
  } finally {
    if (original === undefined) delete process.env.E2E_AGENT_PASSWORD;
    else process.env.E2E_AGENT_PASSWORD = original;
  }
});
