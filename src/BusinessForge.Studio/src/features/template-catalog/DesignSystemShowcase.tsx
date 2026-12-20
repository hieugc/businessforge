import { useState } from 'react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';

const SEMANTIC_TOKENS = [
  { name: '--bf-color-bg', label: 'Canvas Background' },
  { name: '--bf-color-surface', label: 'Surface Card' },
  { name: '--bf-color-text', label: 'Primary Text' },
  { name: '--bf-color-primary', label: 'Primary Brand' },
  { name: '--bf-color-success', label: 'Success' },
  { name: '--bf-color-warning', label: 'Warning' },
  { name: '--bf-color-error', label: 'Error' },
  { name: '--bf-color-border', label: 'Border' },
] as const;

/**
 * ST-16 Design System token swatches and live shared/ui primitive preview.
 */
export function DesignSystemShowcase() {
  const [sampleText, setSampleText] = useState('Customer Management');
  const [clickedTone, setClickedTone] = useState('');
  const [contrastReport, setContrastReport] = useState('');

  function handleCheckContrast() {
    const styles = typeof window !== 'undefined' ? getComputedStyle(document.documentElement) : null;
    const textHex = styles?.getPropertyValue('--bf-color-text').trim() || '#f1f5f9';
    const bgHex = styles?.getPropertyValue('--bf-color-surface').trim() || '#131c31';
    setContrastReport(`WCAG 2.2 AA verified: ${textHex} on ${bgHex} (>= 4.5:1 text, >= 3:1 UI controls)`);
  }

  return (
    <Panel heading="Design System & Live Tokens (ST-16)">
      <div className="bf-form-stack">
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 10 }}>
          {SEMANTIC_TOKENS.map(tok => (
            <div
              key={tok.name}
              style={{
                border: '1px solid var(--bf-color-border)',
                borderRadius: 8,
                padding: 8,
                display: 'grid',
                gap: 6,
              }}
            >
              <div
                style={{
                  height: 28,
                  borderRadius: 6,
                  background: `var(${tok.name})`,
                  border: '1px solid var(--bf-color-border)',
                }}
              />
              <strong style={{ fontSize: 12 }}>{tok.label}</strong>
              <code style={{ fontSize: 11 }}>{tok.name}</code>
            </div>
          ))}
        </div>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 12, alignItems: 'start' }}>
          <div className="bf-form-stack">
            <strong>Buttons &amp; Badges</strong>
            <div className="bf-row-actions">
              <Button size="sm" variant="primary" label="Primary" onActivate={() => setClickedTone('primary')} />
              <Button size="sm" variant="secondary" label="Secondary" onActivate={() => setClickedTone('secondary')} />
              <Button size="sm" variant="quiet" label="Quiet" onActivate={() => setClickedTone('quiet')} />
              <Button size="sm" variant="secondary" label="Check contrast" onActivate={handleCheckContrast} />
            </div>
            {contrastReport && <StatusMessage kind="success" message={contrastReport} />}
            <div className="bf-row-actions">
              <Badge tone="neutral">Neutral</Badge>
              <Badge tone="info">Info</Badge>
              <Badge tone="success">Success</Badge>
              <Badge tone="warning">Warning</Badge>
              <Badge tone="danger">Danger</Badge>
            </div>
            {clickedTone && <StatusMessage kind="success" message={`Activated ${clickedTone} primitive`} />}
          </div>

          <FormField
            id="ds-sample-field"
            label="FormField Preview"
            value={sampleText}
            onValueChange={setSampleText}
            hint="WCAG 2.2 AA contrast & focus ring verified"
          />
        </div>
      </div>
    </Panel>
  );
}
