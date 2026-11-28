import { useProductivityTelemetry } from '@/hooks/useProductivityTelemetry';

export const ProductivityTelemetryTracker = () => {
  useProductivityTelemetry();
  return null;
};
