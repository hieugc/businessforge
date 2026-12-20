// Studio only. Match native controls only where the shared API is a known substitute.
export const nativeReuse = Object.freeze({
  button: {
    component: 'Button',
    fix: 'Use label and onActivate instead of children and onClick; preserve type (set type=submit for forms), disabled/busy and ariaLabel.',
  },
  input: {
    component: 'FormField',
    fix: 'Move the label/id, value and validation into FormField; use onValueChange, map hint/error and preserve required, autoComplete and inputRef.',
  },
  table: {
    component: 'DataTable',
    fix: 'Declare columns and rows, use a stable rowKey and meaningful caption; preserve empty, loading and error behavior at the screen boundary.',
  },
  dialog: {
    component: 'Modal',
    fix: 'Pass open, title, onClose and children; preserve Escape, discard confirmation and return focus. If the modal cannot support the flow, review an extension first.',
  },
});

export const textFieldTypes = Object.freeze(['text', 'password', 'email', 'search']);
export const sharedUiRoot = 'src/BusinessForge.Studio/src/shared/ui/';
export const reuseCheckCommand = 'bash scripts/quality/frontend-lint.sh';

// Guidance, not syntax bans: these are not inferable from a generic HTML tag.
export const manualReuse = Object.freeze({
  AppShell: 'Workspace navigation/layout; compose features through the app shell. Do not embed a second shell.',
  Badge: 'Compact status labels; keep the status text, not only a color.',
  BrandLogo: 'BusinessForge brand marks and supported variants; do not duplicate SVGs.',
  EmptyState: 'A successful empty result, with meaningful explanation and allowed action. Not a substitute for loading or error.',
  Icon: 'Use an existing named icon; decorative icons do not name interactive buttons.',
  PageHeader: 'Page title and related actions; check that the screen owns one primary heading.',
  Panel: 'Grouped content with a meaningful heading; ordinary layout wrappers remain valid.',
  StatusMessage: 'Validation/loading/success/error feedback with the appropriate announcement semantics.',
  Tabs: 'A set of sibling panels; preserve controlled selection and its keyboard behavior.',
  ThemePicker: 'Use the existing theme preference path; do not introduce a second store.',
  ToastProvider: 'Global bottom-right toast notifications via useToast(); do not mount competing toast viewports or top-center status overlays.',
});

const isRecord = value => value !== null && typeof value === 'object' && !Array.isArray(value);

function validateBaseline(baseline, label) {
  if (!isRecord(baseline)) throw new TypeError(label + ' baseline must be an object.');
  for (const [file, counts] of Object.entries(baseline)) {
    if (!/^(app|features)\/(?:[A-Za-z0-9_-]+\/)*[A-Za-z0-9_.-]+\.tsx$/.test(file) || !isRecord(counts)) {
      throw new TypeError(label + ' baseline has an invalid Studio file: ' + file);
    }
    for (const [tag, count] of Object.entries(counts)) {
      if (!Object.hasOwn(nativeReuse, tag) || !Number.isSafeInteger(count) || count < 1) {
        throw new TypeError(label + ' baseline has an invalid allowance: ' + file + ', ' + tag);
      }
    }
  }
}

export function compareUiReuseBaseline(previous, candidate) {
  validateBaseline(previous, 'Previous');
  validateBaseline(candidate, 'Candidate');
  const increases = [];
  for (const file of Object.keys(candidate).sort()) {
    for (const tag of Object.keys(candidate[file]).sort()) {
      const before = Object.hasOwn(previous, file) ? previous[file][tag] ?? 0 : 0;
      const after = candidate[file][tag];
      if (after > before) increases.push({ file, tag, before, after, component: nativeReuse[tag].component });
    }
  }
  return increases;
}
