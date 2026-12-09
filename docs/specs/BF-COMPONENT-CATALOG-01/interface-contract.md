# Interface Contract — BF-COMPONENT-CATALOG-01

```ts
export interface ComponentDescriptor {
  readonly id: string;
  readonly version: string;
  category: 'action' | 'form' | 'data' | 'layout' | 'feedback' | 'visualization';
  runtimeScope: 'studio' | 'generated' | 'both';
  license: string;
  variants: readonly string[];
  slots: readonly string[];
}
```
