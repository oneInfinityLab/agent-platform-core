import React, { type ErrorInfo, type ReactNode } from "react";
import { createAppError, type AppError } from "./appError";
import { DiagnosticNotice } from "./DiagnosticNotice";

type State = { error: AppError | null };
export class AppErrorBoundary extends React.Component<{ children: ReactNode }, State> {
  state: State = { error: null };
  static getDerivedStateFromError(): State { return { error: createAppError({ category: "unexpected", code: "UNEXPECTED_ERROR", title: "The application could not display this screen", message: "An unexpected rendering error occurred.", action: "Reload the application. If the problem continues, share the diagnostic reference.", retryable: true, operation: "render" }) }; }
  componentDidCatch(_error: Error, _info: ErrorInfo) { /* Intentionally avoid logging exception content that may contain sensitive data. */ }
  render() { return this.state.error ? <main className="page"><DiagnosticNotice error={this.state.error} onRetry={() => window.location.reload()} /></main> : this.props.children; }
}
