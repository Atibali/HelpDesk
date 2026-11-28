export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T | null;
}

export interface SystemHealth {
  service: string;
  status: string;
  environment: string;
  databaseStatus: string;
  schemaTableCount: number;
  timestampUtc: string;
}
