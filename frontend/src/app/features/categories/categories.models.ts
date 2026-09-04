/** Mirrors CategoryDto. */
export interface Category {
  id: string;
  name: string;
}

/** Mirrors CreateCategoryRequest and UpdateCategoryRequest, which have the same shape. */
export interface CategoryWriteRequest {
  name: string;
}
