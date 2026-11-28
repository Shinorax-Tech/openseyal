import rawSchemaData from '../../schema.json';
import {
  ResourceSchema,
  SchemaField,
  EnumOption,
  SchemaOperation,
  BatchConstraints,
} from './types';

export * from './types';

export const schema = rawSchemaData as Record<string, ResourceSchema>;

export type ResourceName = keyof typeof rawSchemaData;
export type ResourceFieldName<R extends ResourceName> = keyof (typeof rawSchemaData)[R]['fields'];

/**
 * Returns the resource schema definition.
 */
export function getSchema<R extends ResourceName>(resource: R): ResourceSchema | undefined {
  return schema[resource as string];
}

/**
 * Returns the metadata definition for a specific field on a resource.
 */
export function getField<R extends ResourceName, F extends ResourceFieldName<R>>(
  resource: R,
  field: F,
): SchemaField | undefined {
  const resourceSchema = getSchema(resource);
  return resourceSchema?.fields?.[field as string];
}

/**
 * Retrieves the available options for enum or enum-multi fields.
 */
export function getFieldOptions<R extends ResourceName, F extends ResourceFieldName<R>>(
  resource: R,
  field: F,
): EnumOption[] {
  const f = getField(resource, field);
  return f?.options ?? [];
}

/**
 * Retrieves the user-facing label for a field.
 */
export function getFieldLabel<R extends ResourceName, F extends ResourceFieldName<R>>(
  resource: R,
  field: F,
): string {
  const f = getField(resource, field);
  return f?.label ?? String(field);
}

/**
 * Maps an enum value to its human-readable label from the schema.
 */
export function getEnumLabel<R extends ResourceName, F extends ResourceFieldName<R>>(
  resource: R,
  field: F,
  value: string,
): string {
  const options = getFieldOptions(resource, field);
  const matched = options.find((opt) => opt.value === value);
  return matched?.label ?? value;
}

/**
 * Checks if the backend resource supports a given HTTP operation (GET, POST, PATCH, DELETE).
 */
export function canPerform(resource: ResourceName, operation: SchemaOperation): boolean {
  const resourceSchema = getSchema(resource);
  return resourceSchema?.operations?.includes(operation) ?? false;
}

/**
 * Returns batch constraints (MaxCreate, MaxUpdate, MaxDelete) for a resource.
 */
export function getBatchConstraints(resource: ResourceName): BatchConstraints | undefined {
  return getSchema(resource)?.batchConstraints;
}
