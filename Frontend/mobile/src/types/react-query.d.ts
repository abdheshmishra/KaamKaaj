import '@tanstack/react-query'

declare module '@tanstack/react-query' {
  interface Register {
    /** `blocking`: the text key shown in the "Please wait" dialog while this action runs (components/BusyDialog). */
    mutationMeta: { blocking?: string }
  }
}
