import { ResourceName, ResourceFieldName, getField } from '../../schema';
import { GridifyQueryBuilder } from './GridifyQueryBuilder';
import { ConditionalOperator } from './GridifyOperator';

export * from './GridifyOperator';
export * from './IGridifyQuery';
export * from './GridifyQueryBuilderOptions';
export * from './GridifyQueryBuilder';

/**
 * Schema-aware Gridify query builder providing autocomplete and validation against schema.json.
 */
export class ResourceQueryBuilder<R extends ResourceName> extends GridifyQueryBuilder {
  constructor(public readonly resource: R) {
    super();
  }

  addResourceCondition<F extends ResourceFieldName<R>>(
    field: F,
    operator: ConditionalOperator | string,
    value: string | number | boolean,
    caseSensitive: boolean = true,
    escapeValue: boolean = true,
  ): this {
    const schemaField = getField(this.resource, field);
    if (schemaField && schemaField.filterable === false) {
      console.warn(
        `Field "${String(field)}" on resource "${String(this.resource)}" is marked as non-filterable in schema.json.`,
      );
    }
    this.addCondition(String(field), operator, value, caseSensitive, escapeValue);
    return this;
  }

  addResourceOrderBy<F extends ResourceFieldName<R>>(field: F, descending: boolean = false): this {
    const schemaField = getField(this.resource, field);
    if (schemaField && schemaField.sortable === false) {
      console.warn(
        `Field "${String(field)}" on resource "${String(this.resource)}" is marked as non-sortable in schema.json.`,
      );
    }
    this.addOrderBy(String(field), descending);
    return this;
  }
}

export function createResourceQueryBuilder<R extends ResourceName>(
  resource: R,
): ResourceQueryBuilder<R> {
  return new ResourceQueryBuilder(resource);
}
