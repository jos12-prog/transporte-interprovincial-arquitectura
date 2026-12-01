import { authenticatedFetch } from '@/api/authenticatedFetch';
import type { AuthSession } from '@/api/identity';

export interface AgencyDashboard {
  salesToday: number;
  salesThisMonth: number;
  ticketsIssuedToday: number;
  averageUpcomingOccupancy: number;
  salesByChannelToday: Array<{ channel: string; amount: number }>;
  salesByDay: Array<{ localDate: string; totalAmount: number; issuedTickets: number }>;
  upcomingTrips: Array<{ tripId: string; origin: string; destination: string; vehicleName: string; vehicleModelName: string; departureAtUtc: string; capacity: number; confirmedSeats: number; occupancyPercent: number }>;
  alerts: Array<{ tripId: string; destination: string; departureAtUtc: string; confirmedSeats: number; capacity: number; occupancyPercent: number }>;
}

export async function getAgencyDashboard(session: AuthSession, agencyId: string): Promise<AgencyDashboard> {
  const response = await authenticatedFetch(`/api/v1/admin/agencies/${agencyId}/dashboard`, session.accessToken);
  const body = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(body.detail ?? body.title ?? `Error HTTP ${response.status}`);
  return body as AgencyDashboard;
}
