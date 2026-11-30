export function formatVehicleName(displayName?: string | null, modelName?: string | null): string {
  const display = displayName?.trim() ?? '';
  const model = modelName?.trim() ?? '';
  if (!display) return model;
  if (!model || display.replace(/\s+/g, '').toLocaleLowerCase() === model.replace(/\s+/g, '').toLocaleLowerCase()) return display;
  return `${display} · ${model}`;
}
