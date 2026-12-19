import {StrictMode} from 'react';
import {createRoot} from 'react-dom/client';
import {App} from '../App';
import '../../shared/design-system/tokens.css';
import '../../shared/design-system/tailwind.css';
import '../shell/style.css';
import '../shell/modern.css';
import '../shell/stitch-parity.css';

createRoot(document.getElementById('root')!).render(<StrictMode><App /></StrictMode>);
