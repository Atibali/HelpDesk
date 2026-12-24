export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T | null;
}

export interface HealthCheckComponent {
  name: string;
  status: string;
  durationMs: number;
  description: string | null;
}

export interface SystemLiveness {
  service: string;
  status: string;
  environment: string;
  uptimeSeconds: number;
  timestampUtc: string;
}

export interface SystemHealth {
  service: string;
  status: string;
  environment: string;
  databaseStatus: string;
  schemaTableCount: number;
  timestampUtc: string;
  uptimeSeconds?: number;
  databaseLatencyMs?: number;
  memoryAllocatedMb?: number;
  checks?: HealthCheckComponent[] | null;
}
