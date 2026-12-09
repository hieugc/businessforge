import type {ComponentType} from 'react';
import type {
  ContractDiagnostic,
  ExtensionSlotVersion,
  ExtensionValidation,
  FrontendExtensionPolicy,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';

function majorVersion(version: string): string {
  const trimmed = version.trim();
  const dot = trimmed.indexOf('.');
  return dot >= 0 ? trimmed.slice(0, dot) : trimmed;
}

export function createFrontendExtensionPolicy<Slots extends Record<string, object>>(): FrontendExtensionPolicy<Slots> {
  return {
    resolve<K extends Extract<keyof Slots, string>>(
      registry: {[S in keyof Slots]?: ComponentType<Slots[S]>},
      key: K,
    ): ComponentType<Slots[K]> | undefined {
      if (!Object.hasOwn(registry, key)) return undefined;
      return registry[key];
    },

    validate(
      previous: readonly ExtensionSlotVersion[],
      next: readonly ExtensionSlotVersion[],
      bindings: {[S in keyof Slots]?: ComponentType<Slots[S]>},
    ): ExtensionValidation {
      const diagnostics: ContractDiagnostic[] = [];
      const prevMap = new Map<string, string>();
      const nextMap = new Map<string, string>();

      for (const item of previous) {
        prevMap.set(item.key, item.propsVersion);
      }
      for (const item of next) {
        if (nextMap.has(item.key)) {
          diagnostics.push({
            code: 'DUPLICATE_EXTENSION_SLOT',
            path: `slots.${item.key}`,
            message: `Duplicate generated extension slot '${item.key}'.`,
          });
        } else {
          nextMap.set(item.key, item.propsVersion);
        }
      }

      const added = [...nextMap.keys()].filter((k) => !prevMap.has(k)).sort();
      const removed = [...prevMap.keys()].filter((k) => !nextMap.has(k)).sort();
      const incompatible: string[] = [];

      for (const boundKey of Object.keys(bindings).sort()) {
        const binding = bindings[boundKey as keyof Slots];
        if (!binding) continue;
        const nextVersion = nextMap.get(boundKey);
        const prevVersion = prevMap.get(boundKey);
        if (!nextVersion) {
          incompatible.push(boundKey);
          diagnostics.push({
            code: 'EXTENSION_SLOT_REMOVED',
            path: `bindings.${boundKey}`,
            message: `Bound custom extension slot '${boundKey}' no longer exists in regenerated slots.`,
          });
          continue;
        }
        if (prevVersion && majorVersion(prevVersion) !== majorVersion(nextVersion)) {
          incompatible.push(boundKey);
          diagnostics.push({
            code: 'EXTENSION_PROPS_INCOMPATIBLE',
            path: `bindings.${boundKey}`,
            message: `Bound slot '${boundKey}' changed major propsVersion from '${prevVersion}' to '${nextVersion}'.`,
          });
        }
      }

      return {added, removed, incompatible: incompatible.sort(), diagnostics};
    },
  };
}
