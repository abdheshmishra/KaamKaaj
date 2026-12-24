/**
 * Shows a legal text written as plain text: "# " and "## " lines are headings, "- " lines are list items, blank lines
 * separate paragraphs. Nothing in the text is treated as HTML.
 */
export function LegalTextView({ text }: { text: string }) {
  const blocks = text.replace(/\r\n/g, '\n').split(/\n\s*\n/).map(block => block.trim()).filter(Boolean)
  return (
    <div>
      {blocks.map((block, index) => {
        if (block.startsWith('## ')) return <h3 key={index}>{block.slice(3)}</h3>
        if (block.startsWith('# ')) return <h2 key={index}>{block.slice(2)}</h2>
        const lines = block.split('\n')
        if (lines.every(line => line.startsWith('- '))) {
          return <ul key={index}>{lines.map((line, i) => <li key={i}>{line.slice(2)}</li>)}</ul>
        }
        return <p key={index}>{lines.join(' ')}</p>
      })}
    </div>
  )
}
