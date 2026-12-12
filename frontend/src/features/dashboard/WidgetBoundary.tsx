import { Component, type ReactNode } from 'react'

type Props = { name: string; children: ReactNode }
type State = { failed: boolean }

/**
 * Keeps one dashboard widget's error inside its own box, so a bad or missing value never takes down the whole app.
 */
export class WidgetBoundary extends Component<Props, State> {
  state: State = { failed: false }

  static getDerivedStateFromError(): State {
    return { failed: true }
  }

  render() {
    if (!this.state.failed) return this.props.children
    return (
      <p role="alert" className="py-8 text-center text-xs text-muted-foreground">
        {this.props.name} could not be shown. Refresh the page to try again.
      </p>
    )
  }
}
