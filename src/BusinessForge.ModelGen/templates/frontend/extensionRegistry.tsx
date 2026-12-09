import React from 'react';

type Props = {children:React.ReactNode;fallback:React.ReactNode};

export class ExtensionBoundary extends React.Component<Props,{failed:boolean}> {
  state={failed:false};

  static getDerivedStateFromError() {
    return {failed:true};
  }

  render() {
    if(this.state.failed)return <>
      <p role="alert">Custom view unavailable. Showing the default view.</p>
      {this.props.fallback}
    </>;
    return this.props.children;
  }
}
