import type { ApiSchema } from '../../../core/types/api-schema';

// Shapes returned by the Web API's /users endpoints, generated from its OpenAPI document.
export type UserRow = ApiSchema<'UserRecord'>;
export type UserPage = ApiSchema<'PagedResultOfUserRecord'>;
