import { driver } from 'driver.js';
import type { DriveStep } from 'driver.js';
import 'driver.js/dist/driver.css';
import type { Locale } from '../../shared/preferences/preferences';

import {featureTours, type FeatureTour} from '../../shared/ui/feature-tour-steps';

function visibleAnchor(anchor: string): HTMLElement | null {
  const element=document.querySelector<HTMLElement>('[data-tour="'+anchor+'"]');
  return element&&element.getClientRects().length>0&&!element.closest('[hidden]')?element:null;
}

export function buildOnboardingTourSteps(locale: Locale, feature: FeatureTour='workspace'): DriveStep[] {
  return featureTours[feature].map(([anchor,vi,en])=>({
    element:'[data-tour="'+anchor+'"]',
    popover:{title:locale==='en'?'Feature guide':'Hướng dẫn tính năng',description:locale==='en'?en:vi,side:'bottom',align:'start'},
  }));
}

function activeFeature(): FeatureTour {
  const candidates: readonly [string,FeatureTour][]=[
    ['sign-in','auth'], ['project-code','code'], ['project-generation','generation'], ['project-graph','graph'], ['project-testing','testing'],
    ['project-review','review'], ['business-workbench','business'], ['entity-designer','model'],
    ['project-process','workbench'], ['project-catalog','projects'], ['template-catalog','templates'],
    ['factory-inventory','factory'], ['feature-guide','guide'],
  ];
  return candidates.find(([anchor])=>visibleAnchor(anchor))?.[1]??'workspace';
}

/** Launches the interactive Driver.js User Onboarding Tour over mounted Studio elements. */
let closeActiveTour: (()=>void) | undefined;
export function stopOnboardingTour(): void { closeActiveTour?.(); }

export function startOnboardingTour(locale: Locale, onDestroyed?: () => void): void {
  stopOnboardingTour();
  const feature=activeFeature();
  const steps=buildOnboardingTourSteps(locale,feature).flatMap((step,index)=>{
    const element=visibleAnchor(featureTours[feature][index][0]);
    return element?[{...step,element}]:[];
  });
  const previous=document.activeElement instanceof HTMLElement?document.activeElement:null;
  if (steps.length === 0) return;

  const instance = driver({
    showProgress: true,
    disableActiveInteraction: true,
    animate: !window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    allowClose: true,
    nextBtnText: locale === 'en' ? 'Next →' : 'Tiếp →',
    prevBtnText: locale === 'en' ? '← Back' : '← Trước',
    doneBtnText: locale === 'en' ? 'Done' : 'Hoàn tất',
    steps,
    onDestroyed:()=>{closeActiveTour=undefined;previous?.focus();onDestroyed?.();},
  });
  closeActiveTour=()=>instance.destroy();
  instance.drive();
}
