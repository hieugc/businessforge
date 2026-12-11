import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { GuideModal } from '/src/features/guide/GuideModal';

function ControlledGuide() {
  const [open, setOpen] = useState(false);
  const [dismissals, setDismissals] = useState(0);

  useEffect(() => {
    const close = () => setOpen(false);
    window.addEventListener('fixture:parent-close', close);
    return () => window.removeEventListener('fixture:parent-close', close);
  }, []);

  return <main data-dismissals={dismissals}>
    <button onClick={() => setOpen(true)}>Open controlled Guide</button>
    <button>Other control</button>
    <GuideModal open={open} onClose={() => {
      setDismissals(count => count + 1);
      setOpen(false);
    }} />
  </main>;
}

createRoot(document.getElementById('root')).render(<ControlledGuide />);
