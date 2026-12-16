import { useState } from 'react';
import { createRoot } from 'react-dom/client';
import '/src/shared/design-system/tokens.css';
import '/src/shared/design-system/tailwind.css';
import '/src/app/shell/style.css';
import '/src/app/shell/modern.css';
import { PreferencesControls } from '/src/shared/preferences/PreferencesControls';
import { PreferencesProvider } from '/src/shared/preferences/PreferencesProvider';
import { Badge } from '/src/shared/ui/Badge';
import { Button } from '/src/shared/ui/Button';
import { DataTable } from '/src/shared/ui/DataTable';
import { FormField } from '/src/shared/ui/FormField';
import { Modal } from '/src/shared/ui/Modal';
import { PageHeader } from '/src/shared/ui/PageHeader';

const columns = [
  { key: 'name', header: 'Name', render: row => row.name },
  { key: 'status', header: 'Status', render: () => <Badge tone="success">Ready</Badge> },
];
const rows = [{ id: 'example', name: 'Example' }];

function SharedControls() {
  const [open, setOpen] = useState(false);
  const [name, setName] = useState('');
  const close = () => setOpen(false);

  return (
    <main>
      <PreferencesControls />
      <section aria-label="Shared controls" className="panel">
        <PageHeader title="Design system" />
        <DataTable caption="Studio components" columns={columns} rows={rows} rowKey={row => row.id} />
        <Button label="Open details" onActivate={() => setOpen(true)} />
        <Modal open={open} title="Details" onClose={close} footer={<Button label="OK" onActivate={close} />}>
          <FormField id="support-name" label="Name" value={name} onValueChange={setName} />
        </Modal>
      </section>
    </main>
  );
}

createRoot(document.getElementById('root')).render(
  <PreferencesProvider><SharedControls /></PreferencesProvider>
);
