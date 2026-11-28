export async function runSequentialBatch<T>(
  items: T[],
  run: (item: T) => Promise<unknown>,
  onProgress: (completed: number) => void,
): Promise<{ succeeded: T[]; failed: Array<{ item: T; error: unknown }> }> {
  const succeeded: T[] = [];
  const failed: Array<{ item: T; error: unknown }> = [];

  for (const [index, item] of items.entries()) {
    try {
      await run(item);
      succeeded.push(item);
    } catch (error) {
      failed.push({ item, error });
    } finally {
      onProgress(index + 1);
    }
  }

  return { succeeded, failed };
}
