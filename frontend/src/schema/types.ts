export type SchemaOperation = 'GET' | 'POST' | 'PATCH' | 'DELETE';

export type SchemaFieldType =
  | 'string'
  | 'number'
  | 'boolean'
  | 'uuid'
  | 'date'
  | 'datetime'
  | 'time'
  | 'enum'
  | 'enum-multi'
  | 'object'
  | 'array'
  | 'json';

export interface EnumOption {
  value: string;
  label: string;
  description?: string;
}

export interface SchemaField {
  label: string;
  type: SchemaFieldType | string;
  filterable?: boolean;
  sortable?: boolean;
  operations?: string[];
  options?: EnumOption[];
  itemSchema?: Record<string, unknown>;
}

export interface BatchConstraints {
  MaxApprove?: number;
  MaxCreate?: number;
  MaxUpdate?: number;
  MaxDelete?: number;
}

export interface ResourceSchema {
  resource: string;
  operations: SchemaOperation[];
  batchConstraints?: BatchConstraints;
  fields: Record<string, SchemaField>;
  relations: string[];
}

export type SchemaRegistryData = Record<string, ResourceSchema>;
