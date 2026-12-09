import type {ComponentType} from 'react';
import {extensionSlotKinds} from './generated/extension-slots';

type Slot = keyof typeof extensionSlotKinds;
type SlotKind = 'list'|'detail';
type Row = Readonly<Record<string,unknown>>;

export type ListExtensionProps = {
  readonly resource: string;
  readonly columns: readonly string[];
  readonly rows: readonly Row[];
  readonly total: number;
  readonly page: number;
  readonly pageSize: number;
};

export type DetailExtensionProps = {
  readonly resource: string;
  readonly id: string;
  readonly row: Row;
};

type SlotProps = {list:ListExtensionProps;detail:DetailExtensionProps};
type SlotsOf<K extends SlotKind> = {[S in Slot]:(typeof extensionSlotKinds)[S] extends K ? S : never}[Slot];
export type ExtensionRegistry = {[S in Slot]?:ComponentType<SlotProps[(typeof extensionSlotKinds)[S]]>};

// The generated bridge always calls this, even if custom source omits an
// optional `satisfies ExtensionRegistry` annotation of its own.
export function defineExtensions<T extends ExtensionRegistry>(
  value:T & Record<Exclude<keyof T,Slot>,never>
):ExtensionRegistry {
  return value;
}

export function resolveExtension<K extends SlotKind>(registry:ExtensionRegistry,featureId:string,kind:K) {
  const key=featureId+'.'+kind;
  if(!Object.hasOwn(extensionSlotKinds,key)||!Object.hasOwn(registry,key))return undefined;
  return registry[key as SlotsOf<K>] as ComponentType<SlotProps[K]> | undefined;
}
