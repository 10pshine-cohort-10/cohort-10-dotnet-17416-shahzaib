export const STATUSES = { Pending: 'Pending', InProgress: 'In progress', Completed: 'Completed' }
export const PRIORITIES = { Low: 'Low', Medium: 'Medium', High: 'High' }

export const options = (labels) =>
  Object.entries(labels).map(([value, label]) => (
    <option key={value} value={value}>
      {label}
    </option>
  ))
